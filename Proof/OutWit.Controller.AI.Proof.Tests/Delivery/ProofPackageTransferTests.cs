using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Delivery;

/// <summary>
/// A blob's transfer: tried again when the channel fails, given up with its code after the last wait, taken
/// when it ends late, and left at once by a cancel.
/// </summary>
[TestFixture]
public sealed class ProofPackageTransferTests
{
    #region Constants

    private static readonly TimeSpan[] SOON = [TimeSpan.FromMilliseconds(1), TimeSpan.FromMilliseconds(1)];

    #endregion

    #region Fields

    private ProofProfileFolder m_folder = null!;
    private ProofTestBlobService m_blobs = null!;
    private ProofTestLogger m_log = null!;
    private Guid m_blob;

    #endregion

    #region SetUp

    [SetUp]
    public async Task SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_blobs = new ProofTestBlobService(m_folder.In("blobs"));
        m_log = new ProofTestLogger();
        m_blob = await m_blobs.UploadFileAsync(m_folder.Write("a file", "its text"));
    }

    [TearDown]
    public void TearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Tests

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public async Task ATransferThatFailsIsTriedAgainTest(int failures)
    {
        m_blobs.BeforeDownload = _ => m_blobs.Downloads <= failures ? throw new IOException("the channel broke") : Task.CompletedTask;

        Assert.That(await Download(), Is.EqualTo(m_blobs.PathOf(m_blob)));
        Assert.That(m_blobs.Downloads, Is.EqualTo(failures + 1));
        Assert.That(m_log.Lines.Count(line => line.Level == LogLevel.Warning), Is.EqualTo(failures));
    }

    [Test]
    public void ATransferThatFailsToTheEndHasItsCodeAndNoWordsOfTheChannelTest()
    {
        m_blobs.BeforeDownload = _ => throw new IOException("the channel's own words");
        m_blobs.BeforeUpload = _ => throw new IOException("the channel's own words");

        var down = Assert.ThrowsAsync<ProofPackageException>(() => Download())!;
        var up = Assert.ThrowsAsync<ProofPackageException>(() => ProofPackageTransfer.UploadAsync(m_blobs, m_folder.In("a file"), "a file", m_log, CancellationToken.None, SOON))!;
        Assert.Multiple(() =>
        {
            Assert.That(down.Code, Is.EqualTo(ProofResultWords.DOWNLOAD_FAILED));
            Assert.That(up.Code, Is.EqualTo(ProofResultWords.UPLOAD_FAILED));
            Assert.That(down.Message + up.Message, Does.Not.Contain("own words"));
            Assert.That(m_blobs.Downloads, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task ATransferThatEndsAfterItsTimeIsTakenTest()
    {
        var ended = new TaskCompletionSource();
        m_blobs.BeforeDownload = _ => ended.Task;
        var running = Download(attempt: TimeSpan.FromMilliseconds(50), late: TimeSpan.FromSeconds(30));
        while (m_log.Lines.IsEmpty)
            await Task.Delay(10);

        ended.SetResult();

        Assert.That(await running, Is.EqualTo(m_blobs.PathOf(m_blob)));
        Assert.That(m_blobs.Downloads, Is.EqualTo(1), "no second one beside it");
    }

    [Test]
    public async Task ACancelLeavesATransferAtOnceTest()
    {
        m_blobs.BeforeDownload = _ => new TaskCompletionSource().Task;
        using var cancel = new CancellationTokenSource();
        var running = Download(token: cancel.Token, late: TimeSpan.FromMilliseconds(50));
        await Task.Delay(50);
        var clock = Stopwatch.StartNew();
        await cancel.CancelAsync();

        Assert.That(async () => await running, Throws.InstanceOf<OperationCanceledException>());
        Assert.That(clock.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
    }

    [Test]
    public void AnAttemptHasTheTimeItsBytesTakeTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofPackageTransfer.TransferTimeout(0), Is.EqualTo(ProofPackageTransfer.TRANSFER_BASE_TIME));
            Assert.That(ProofPackageTransfer.TransferTimeout(-5), Is.EqualTo(ProofPackageTransfer.TRANSFER_BASE_TIME));
            Assert.That(ProofPackageTransfer.TransferTimeout(32 * 1024 * 100), Is.EqualTo(ProofPackageTransfer.TRANSFER_BASE_TIME + TimeSpan.FromSeconds(100)));
        });
    }

    #endregion

    #region Degree Tests

    [Test]
    public async Task AFewUploadsRunAtOnceTest()
    {
        var (running, most) = (0, 0);
        var gate = new object();
        m_blobs.BeforeUpload = async _ =>
        {
            lock (gate)
                most = Math.Max(most, ++running);

            await Task.Delay(20);
            lock (gate)
                running--;
        };
        await Task.WhenAll(Enumerable.Range(0, 24).Select(_ => ProofPackageTransfer.UploadAsync(m_blobs, m_folder.In("a file"), "a file", m_log, CancellationToken.None, SOON)));

        Assert.That(most, Is.GreaterThan(1).And.LessThanOrEqualTo(ProofPackageTransfer.SEND_DEGREE), "a machine's line is one, however many exports it ended together");
    }

    #endregion

    #region Tools

    private Task<string> Download(CancellationToken token = default, TimeSpan? attempt = null, TimeSpan? late = null)
    {
        return ProofPackageTransfer.DownloadAsync(m_blobs, m_blob, 10, "a package", m_log, token, SOON, attempt, late);
    }

    #endregion
}
