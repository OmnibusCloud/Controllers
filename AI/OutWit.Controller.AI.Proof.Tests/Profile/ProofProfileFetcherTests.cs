using System.Diagnostics;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The fetch of a pinned archive: what comes is the pinned archive or a failure in words, the bytes are
/// counted, a break is taken up where it was, a wrong file is deleted, and a cancel leaves what the
/// next fetch goes on from.
/// </summary>
[TestFixture]
public sealed class ProofProfileFetcherTests : ProofProfileFetcherTestBase
{
    #region Honest Tests

    [Test]
    public async Task AnArchiveIsFetchedWholeAndItsBytesAreCountedTest()
    {
        var told = new List<long>();

        var fetched = await m_fetcher.FetchAsync(Archive(new ProofProfileServerFile(BYTES)), m_file, told.Add, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(m_file), Is.EqualTo(BYTES));
            Assert.That((fetched.Bytes, fetched.Resumed, fetched.Attempts), Is.EqualTo(((long)SIZE, 0L, 1)));
            Assert.That(told[0], Is.Zero);
            Assert.That(told, Is.Ordered);
            Assert.That(told[^1], Is.EqualTo(SIZE));
        });
    }

    [Test]
    public async Task AnArchiveThatIsThereIsNotAskedForAgainTest()
    {
        File.WriteAllBytes(m_file, BYTES);

        var fetched = await m_fetcher.FetchAsync(Archive(new ProofProfileServerFile(BYTES)), m_file, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That((fetched.Bytes, fetched.Resumed, fetched.Attempts), Is.EqualTo((0L, (long)SIZE, 0)));
            Assert.That(m_server.Requests, Is.Empty);
        });
    }

    [Test]
    public async Task WhatAnEarlierFetchLeftIsGoneOnFromTest()
    {
        File.WriteAllBytes(m_file, BYTES[..1_000_000]);

        var fetched = await m_fetcher.FetchAsync(Archive(new ProofProfileServerFile(BYTES)), m_file, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(m_file), Is.EqualTo(BYTES));
            Assert.That((fetched.Bytes, fetched.Resumed), Is.EqualTo((SIZE - 1_000_000L, 1_000_000L)));
            Assert.That(m_server.Requests, Is.EqualTo(new[] { "/archive from 1000000" }));
        });
    }

    [Test]
    public async Task ALineThatBreaksAgainAndAgainStillEndsWithTheArchiveTest()
    {
        // Ten breaks, more than the attempts that may bring nothing: each brings a part.
        var file = new ProofProfileServerFile(BYTES) { BreakAt = (_, from) => from + SIZE / 10 };
        using var fetcher = new ProofProfileFetcher(Policy(progress: 1000));

        var fetched = await fetcher.FetchAsync(Archive(file), m_file, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(m_file), Is.EqualTo(BYTES));
            Assert.That(fetched.Bytes, Is.EqualTo(SIZE), "no byte was asked for twice");
            Assert.That(fetched.Resumed, Is.Zero, "nothing of an earlier fetch");
            Assert.That(fetched.Attempts, Is.GreaterThan(Policy().Barren));
        });
    }

    [Test]
    public async Task ARedirectToAHostOfTheArchiveIsFollowedWithItsRangeTest()
    {
        File.WriteAllBytes(m_file, BYTES[..10]);
        var real = m_server.Serve("real", new ProofProfileServerFile(BYTES));
        var archive = Archive(new ProofProfileServerFile(BYTES) { Head = (_, _) => $"HTTP/1.1 302 Found\nLocation: {real}\nContent-Length: 0" });

        await m_fetcher.FetchAsync(archive, m_file, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(m_file), Is.EqualTo(BYTES));
            Assert.That(m_server.Requests, Is.EqualTo(new[] { "/archive from 10", "/real from 10" }));
        });
    }

    #endregion

    #region Digest Tests

    [Test]
    public void AnotherFileOfTheSameSizeIsDeletedTest()
    {
        var other = (byte[])BYTES.Clone();
        other[SIZE / 2] ^= 1;
        var archive = Archive(new ProofProfileServerFile(other));

        var failure = Fails(archive);

        Assert.Multiple(() =>
        {
            Assert.That(failure.Fault, Is.EqualTo(ProofProfileFault.Digest));
            Assert.That(failure.Message, Does.Contain(ProofProfileSample.Digest(other)).And.Contain(archive.Sha256).And.Contain("deleted"));
            Assert.That(File.Exists(m_file), Is.False);
            Assert.That(m_server.Requests, Has.Count.EqualTo(1), "a wrong file is not asked for again");
        });
    }

    [Test]
    public void AWrongFirstPartOfAnEarlierFetchIsDeletedWithTheRestTest()
    {
        File.WriteAllBytes(m_file, new byte[1000]);

        Assert.That(Fails(Archive(new ProofProfileServerFile(BYTES))).Fault, Is.EqualTo(ProofProfileFault.Digest));
        Assert.That(File.Exists(m_file), Is.False, "the next fetch starts over");
    }

    [Test]
    public async Task AFileLongerThanTheArchiveIsThrownAwayTest()
    {
        File.WriteAllBytes(m_file, new byte[SIZE + 1]);

        var fetched = await m_fetcher.FetchAsync(Archive(new ProofProfileServerFile(BYTES)), m_file, null, CancellationToken.None);

        Assert.That((fetched.Bytes, fetched.Resumed), Is.EqualTo(((long)SIZE, 0L)));
    }

    [Test]
    public void MoreBytesThanPinnedAreNotTakenTest()
    {
        // The server gives no length, so only the count of what comes can tell.
        byte[] longer = [.. BYTES, .. new byte[1 << 20]];
        var file = new ProofProfileServerFile(longer) { Head = (_, _) => "HTTP/1.1 200 OK", BodyAfterHead = true };

        var failure = Fails(Archive(file));

        Assert.Multiple(() =>
        {
            Assert.That(failure.Message, Does.Contain($"sends more than the {SIZE} bytes"));
            Assert.That(new FileInfo(m_file).Length, Is.LessThanOrEqualTo(SIZE));
        });
    }

    [Test]
    public void AServerThatStatesAnotherSizeIsNotReadTest()
    {
        var failure = Fails(Archive(new ProofProfileServerFile([.. BYTES, 0])));

        Assert.Multiple(() =>
        {
            Assert.That(failure.Message, Does.Contain($"answers with {SIZE + 1} bytes, and the archive has {SIZE}"));
            Assert.That(File.Exists(m_file), Is.False);
        });
    }

    #endregion

    #region Cancel Tests

    [Test]
    public async Task ACancelLeavesTheFirstPartForTheNextFetchTest()
    {
        using var source = new CancellationTokenSource();
        var archive = Archive(new ProofProfileServerFile(BYTES) { Pace = TimeSpan.FromMilliseconds(5) });

        Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(), () => m_fetcher.FetchAsync(archive, m_file, have =>
        {
            if (have > SIZE / 2)
                source.Cancel();
        }, source.Token));

        var left = File.ReadAllBytes(m_file);
        Assert.That(left, Has.Length.GreaterThan(SIZE / 2).And.Length.LessThan(SIZE));
        Assert.That(left, Is.EqualTo(BYTES[..left.Length]), "the archive's first part, and nothing else");

        var fetched = await m_fetcher.FetchAsync(archive, m_file, null, CancellationToken.None);

        Assert.That((fetched.Bytes, fetched.Resumed), Is.EqualTo(((long)SIZE - left.Length, (long)left.Length)));
    }

    [Test]
    public void ACancelEndsAFetchThatWaitsTest()
    {
        using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        using var fetcher = new ProofProfileFetcher(new ProofProfileFetchPolicy { Stall = TimeSpan.FromMinutes(10), Delay = TimeSpan.FromMinutes(10), LongestDelay = TimeSpan.FromMinutes(10) });
        var watch = Stopwatch.StartNew();

        Assert.ThrowsAsync(Is.InstanceOf<OperationCanceledException>(), () => fetcher.FetchAsync(Archive(new ProofProfileServerFile(BYTES) { SilentAt = (_, _) => 10 }), m_file, null, source.Token));
        Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(20)), "while the server is silent");
    }

    #endregion
}
