using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The fetch against a server that misbehaves in every way a line or a server does: an answer that is
/// not what was asked for is not written, nothing is asked for ever, and no redirect leads where the
/// archive does not come from.
/// </summary>
[TestFixture]
public sealed class ProofProfileFetcherServerTests : ProofProfileFetcherTestBase
{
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
}
