using System.Diagnostics;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// Preparations in processes of their own, on the small profile: a process that is killed in the
/// middle of a step leaves a store the next one goes on from, and two at once do each other no harm.
/// </summary>
[TestFixture]
public sealed class ProofProfileProcessTests
{
    #region Constants

    private static readonly TimeSpan WAIT = TimeSpan.FromMinutes(2);

    #endregion

    #region Fields

    private readonly ProofProfileSample m_sample = new();
    private ProofProfileFolder m_folder = null!;
    private ProofProfileServer m_server = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_server = new ProofProfileServer();
        m_sample.Served(m_server);
    }

    [TearDown]
    public void TearDown()
    {
        m_server.Dispose();
        m_folder.Dispose();
    }

    #endregion

    #region Tests

    [TestCase("Toolchain:Fetch:40%", "Toolchain: the fetch went on from the ")]
    [TestCase("Library:Unpack:50%", "Library: the archive was there whole, left by an earlier preparation; it is unpacked again")]
    [TestCase("Loop:Build:0s", "")]
    public async Task AKilledPreparationIsGoneOnFromTest(string kill, string said)
    {
        var (killedCode, killedSaid) = await RunAsync("--kill", kill);
        Assert.That(killedCode, Is.Not.Zero);
        Assert.That(killedSaid, Does.Contain(ProofProfileHost.KILLED));
        var sent = m_server.Sent;

        var (code, output) = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.Zero, output);
            Assert.That(output, Does.Contain("held; "));
            Assert.That(output, Does.Contain(said));
            Assert.That(m_server.Sent - sent, Is.LessThan(m_sample.ToolchainArchive.Length + m_sample.LibraryArchive.Length), "not from the start");
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "staging")), Is.Empty, "what the killed one left half made is gone");
            Assert.That(new ProofProfileStore(new ProofProfileRootFixed(m_folder.In("store"))).Held(), Has.Count.EqualTo(4));
        });
    }

    [Test]
    public async Task TwoProcessesPrepareOneProfileOnceTest()
    {
        var both = await Task.WhenAll(RunAsync(), RunAsync());

        Assert.Multiple(() =>
        {
            Assert.That(both.Select(run => run.Code), Is.All.Zero, string.Join(Environment.NewLine, both.Select(run => run.Output)));
            Assert.That(m_server.Requests, Has.Count.EqualTo(2), "each archive once");
            Assert.That(both.Count(run => run.Output.Contains(" 0 bytes fetched", StringComparison.Ordinal)), Is.EqualTo(1), "one of them found everything held");
            Assert.That(Directory.GetDirectories(m_folder.In("store", "parts")), Has.Length.EqualTo(4));
        });
    }

    #endregion

    #region Tools

    private async Task<(int Code, string Output)> RunAsync(params string[] more)
    {
        using var process = ProofProfileHost.Start(["prepare", "--root", m_folder.In("store"), "--sample", m_server.Address, .. more]);
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using var source = new CancellationTokenSource(WAIT);
        try
        {
            await process.WaitForExitAsync(source.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail("the process did not end: " + await output + await errors);
        }

        return (process.ExitCode, await output + await errors);
    }

    #endregion
}
