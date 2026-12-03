using System.Diagnostics;
using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The fetch of a pinned archive, against a server on the loopback address that misbehaves in every
/// way a line or a server does: what comes is the pinned archive or a failure in words, the bytes are
/// counted, a break is taken up where it was, and nothing is asked for ever.
/// </summary>
[TestFixture]
public sealed class ProofProfileFetcherTests
{
    #region Constants

    private const int SIZE = 3 * (1 << 20) + 77;

    #endregion

    #region Fields

    private static readonly byte[] BYTES = RandomNumberGenerator.GetBytes(SIZE);

    private ProofProfileFolder m_folder = null!;
    private ProofProfileServer m_server = null!;
    private ProofProfileFetcher m_fetcher = null!;
    private string m_file = "";

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_server = new ProofProfileServer();
        m_fetcher = new ProofProfileFetcher(Policy());
        m_file = m_folder.In("archive");
    }

    [TearDown]
    public void TearDown()
    {
        m_fetcher.Dispose();
        m_server.Dispose();
        m_folder.Dispose();
    }

    #endregion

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

    #region Misbehaving Tests

    [Test]
    public async Task AServerThatGivesTheWholeToARequestForTheRestStartsTheFileOverTest()
    {
        File.WriteAllBytes(m_file, BYTES[..1000]);

        var fetched = await m_fetcher.FetchAsync(Archive(new ProofProfileServerFile(BYTES) { IgnoresRanges = true }), m_file, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(m_file), Is.EqualTo(BYTES));
            Assert.That((fetched.Bytes, fetched.Resumed), Is.EqualTo(((long)SIZE, 0L)));
        });
    }

    [TestCase("bytes 999-{0}/{1}")]
    [TestCase("bytes 1000-{0}/99999999")]
    [TestCase("bytes 1000-2000/{1}")]
    [TestCase("bytes */{1}")]
    public async Task AnAnswerWithAnotherPartThanAskedForIsNotWrittenTest(string range)
    {
        File.WriteAllBytes(m_file, BYTES[..1000]);
        var head = "HTTP/1.1 206 Partial Content\nContent-Range: " + string.Format(range, SIZE - 1, SIZE);
        var file = new ProofProfileServerFile(BYTES) { Head = (turn, _) => turn == 1 ? head : null, BodyAfterHead = true };

        var fetched = await m_fetcher.FetchAsync(Archive(file), m_file, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(m_file), Is.EqualTo(BYTES), "the next request asked for the whole");
            Assert.That(fetched.Resumed, Is.Zero);
            Assert.That(m_server.Requests, Is.EqualTo(new[] { "/archive from 1000", "/archive" }));
        });
    }

    [Test]
    public async Task AServerWithoutSuchAPartIsAskedForTheWholeTest()
    {
        File.WriteAllBytes(m_file, BYTES[..1000]);
        var file = new ProofProfileServerFile(BYTES) { Head = (_, from) => from > 0 ? "HTTP/1.1 416 Range Not Satisfiable\nContent-Length: 0" : null };

        await m_fetcher.FetchAsync(Archive(file), m_file, null, CancellationToken.None);

        Assert.That(File.ReadAllBytes(m_file), Is.EqualTo(BYTES));
    }

    [Test]
    public async Task ASilentServerIsLeftAndAskedAgainTest()
    {
        var file = new ProofProfileServerFile(BYTES) { SilentAt = (turn, _) => turn == 1 ? 100_000 : long.MaxValue };

        var fetched = await m_fetcher.FetchAsync(Archive(file), m_file, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(m_file), Is.EqualTo(BYTES));
            Assert.That(fetched.Bytes, Is.EqualTo(SIZE), "what came before the silence was kept");
        });
    }

    [Test]
    public async Task ABusyServerIsAskedAgainTest()
    {
        var file = new ProofProfileServerFile(BYTES) { Head = (turn, _) => turn < 3 ? "HTTP/1.1 503 Service Unavailable\nRetry-After: 0\nContent-Length: 0" : null };

        var fetched = await m_fetcher.FetchAsync(Archive(file), m_file, null, CancellationToken.None);

        Assert.That(fetched.Attempts, Is.EqualTo(3));
    }

    [Test]
    public void AServerThatAlwaysFailsIsLeftAfterTheAttemptsTest()
    {
        var file = new ProofProfileServerFile(BYTES) { Head = (_, _) => "HTTP/1.1 500 Internal Server Error\nContent-Length: 0" };

        var failure = Fails(Archive(file));

        Assert.Multiple(() =>
        {
            Assert.That(failure.Fault, Is.EqualTo(ProofProfileFault.Fetch));
            Assert.That(failure.Message, Does.Contain("127.0.0.1").And.Contain("answers 500").And.Contain("attempt 3"));
            Assert.That(m_server.Requests, Has.Count.EqualTo(Policy().Barren));
        });
    }

    [Test]
    public void TheAttemptsOfALineThatAlwaysBreaksAreBoundedTest()
    {
        // Every attempt brings enough to count as one that went on, and the archive is far.
        var file = new ProofProfileServerFile(BYTES) { BreakAt = (_, from) => from + 2000 };
        using var fetcher = new ProofProfileFetcher(Policy(progress: 1000));

        var failure = Assert.ThrowsAsync<ProofProfileException>(() => fetcher.FetchAsync(Archive(file), m_file, null, CancellationToken.None))!;

        Assert.Multiple(() =>
        {
            Assert.That(m_server.Requests, Has.Count.EqualTo(Policy().Attempts));
            Assert.That(failure.Message, Does.Contain($"{new FileInfo(m_file).Length} of {SIZE} bytes are kept for the next"));
            Assert.That(new FileInfo(m_file).Length, Is.EqualTo(2000 * Policy().Attempts));
        });
    }

    [TestCase("HTTP/1.1 404 Not Found", "404")]
    [TestCase("HTTP/1.1 403 Forbidden", "403")]
    public void ARefusalOfTheServerIsItsLastWordTest(string status, string number)
    {
        var failure = Fails(Archive(new ProofProfileServerFile(BYTES) { Head = (_, _) => status + "\nContent-Length: 0" }));

        Assert.Multiple(() =>
        {
            Assert.That(failure.Message, Does.Contain("answers " + number));
            Assert.That(m_server.Requests, Has.Count.EqualTo(1));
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

    #region Origin Tests

    [TestCase("https://example.com/archive", "the host example.com")]
    [TestCase("http://github.com/archive", "http, not https")]
    [TestCase("https://github.com.example.com/archive", "the host github.com.example.com")]
    [TestCase("https://github.com:8443/archive", "the port 8443")]
    [TestCase("https://user@github.com/archive", "names a user")]
    [TestCase("ftp://github.com/archive", "ftp, not https")]
    [TestCase("file:///etc/passwd", "file, not https")]
    public void ARedirectElsewhereIsRefusedAndNotFollowedTest(string address, string why)
    {
        var origins = new ProofProfileOrigins(["github.com"], loopback: true);
        var archive = Archive(new ProofProfileServerFile(BYTES) { Head = (_, _) => $"HTTP/1.1 302 Found\nLocation: {address}\nContent-Length: 0" }, origins);

        var failure = Fails(archive);

        Assert.Multiple(() =>
        {
            Assert.That(failure.Fault, Is.EqualTo(ProofProfileFault.Origin));
            Assert.That(failure.Message, Does.Contain("redirects to an address that is refused").And.Contain(why));
            Assert.That(m_server.Requests, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void RedirectsThatDoNotEndAreRefusedTest()
    {
        var archive = Archive(new ProofProfileServerFile(BYTES) { Head = (_, _) => "HTTP/1.1 302 Found\nLocation: /archive\nContent-Length: 0" });

        Assert.That(Fails(archive).Message, Does.Contain("redirects more than"));
        Assert.That(m_server.Requests, Has.Count.LessThan(10));
    }

    [TestCase("https://github.com/OmnibusCloud/Controllers/releases/download/a/b.tar", null)]
    [TestCase("https://release-assets.githubusercontent.com/github-production-release-asset/1?sig=2", null)]
    [TestCase("https://objects.githubusercontent.com/github-production-release-asset/1?sig=2", null)]
    [TestCase("https://GITHUB.com/a", null)]
    [TestCase("http://github.com/a", "not https")]
    [TestCase("http://127.0.0.1:8080/a", "not https")]
    [TestCase("http://localhost/a", "not https")]
    [TestCase("https://127.0.0.1/a", "the host 127.0.0.1")]
    [TestCase("https://raw.githubusercontent.com/a", "the host")]
    [TestCase("https://api.github.com/a", "the host")]
    [TestCase("https://githubusercontent.com/a", "the host")]
    public void ANodeFetchesOnlyFromGitHubsReleaseDownloadsTest(string address, string? why)
    {
        Assert.That(ProofProfileOrigins.GitHub.Refusal(new Uri(address)), why == null ? Is.Null : Does.Contain(why));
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

    #region Tools

    private ProofProfileArchive Archive(ProofProfileServerFile file, ProofProfileOrigins? origins = null)
    {
        return new ProofProfileArchive
        {
            Url = m_server.Serve("archive", file),
            Sha256 = ProofProfileSample.Digest(BYTES),
            Bytes = SIZE,
            Origins = origins ?? new ProofProfileOrigins([], loopback: true)
        };
    }

    private ProofProfileException Fails(ProofProfileArchive archive)
    {
        var failure = Assert.ThrowsAsync<ProofProfileException>(() => m_fetcher.FetchAsync(archive, m_file, null, CancellationToken.None))!;
        Assert.That(failure.Message, Does.Not.Contain(m_folder.Path), "no folder of the machine in the words");
        return failure;
    }

    private static ProofProfileFetchPolicy Policy(long progress = 1 << 20)
    {
        return new ProofProfileFetchPolicy
        {
            Barren = 3,
            Attempts = 15,
            Progress = progress,
            Delay = TimeSpan.FromMilliseconds(1),
            LongestDelay = TimeSpan.FromMilliseconds(5),
            Stall = TimeSpan.FromMilliseconds(700)
        };
    }

    #endregion
}
