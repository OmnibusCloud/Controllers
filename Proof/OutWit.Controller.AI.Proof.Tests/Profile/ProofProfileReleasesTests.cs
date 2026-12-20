using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// A Lean release's archives as GitHub describes them: each platform's archive by its official address, its size and
/// the SHA-256 GitHub states for it; a description that does not state them all is refused in words, and never thrown
/// at as anything else.
/// </summary>
[TestFixture]
public sealed class ProofProfileReleasesTests
{
    #region Constants

    private const string VERSION = "4.35.0";
    private const string DIGEST = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static readonly string[] ASSETS = ["windows", "linux", "darwin_aarch64"];

    #endregion

    #region Parse Tests

    [Test]
    public void EveryPlatformsArchiveIsTakenWithItsDigestTest()
    {
        var archives = ProofProfileReleases.Parse(VERSION, Body(Assets()));

        Assert.Multiple(() =>
        {
            Assert.That(archives.Select(archive => archive.Platform), Is.EqualTo(new[] { ProofDocumentWords.WIN_X64, ProofDocumentWords.LINUX_X64, ProofDocumentWords.OSX_ARM64 }));
            Assert.That(archives[1].Url, Is.EqualTo("https://github.com/leanprover/lean4/releases/download/v4.35.0/lean-4.35.0-linux.tar.zst"));
            Assert.That(archives.Select(archive => (archive.Sha256, archive.Bytes)), Is.All.EqualTo((DIGEST[7..], 1000L)));
        });
    }

    [TestCase("no digest")]
    [TestCase("a digest of another kind")]
    [TestCase("a digest that is none")]
    [TestCase("an address elsewhere")]
    [TestCase("no archive for a platform")]
    [TestCase("an archive twice")]
    [TestCase("no size")]
    [TestCase("a size of nothing")]
    public void ADescriptionThatDoesNotStateAnArchiveIsRefusedTest(string broken)
    {
        var assets = Assets();
        var linux = assets[1];
        switch (broken)
        {
            case "no digest": linux.Remove("digest"); break;
            case "a digest of another kind": linux["digest"] = "sha1:0123456789abcdef0123456789abcdef01234567"; break;
            case "a digest that is none": linux["digest"] = "sha256:none"; break;
            case "an address elsewhere": linux["browser_download_url"] = "https://example.com/lean-4.35.0-linux.tar.zst"; break;
            case "no archive for a platform": assets.RemoveAt(2); break;
            case "an archive twice": assets.Add(new Dictionary<string, object>(linux)); break;
            case "no size": linux.Remove("size"); break;
            default: linux["size"] = 0; break;
        }

        var refusal = Assert.Throws<ProofProfileException>(() => ProofProfileReleases.Parse(VERSION, Body(assets)))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Fault, Is.EqualTo(ProofProfileFault.Digest));
            Assert.That(refusal.Message, Does.Not.Contain("example.com"));
        });
    }

    [TestCase("not JSON at all")]
    [TestCase("[1, 2, 3]")]
    [TestCase("{\"assets\": 7}")]
    [TestCase("{\"assets\": [1, \"two\", null]}")]
    [TestCase("\"a string\"")]
    public void ADescriptionThatIsNoneIsRefusedInWordsTest(string body)
    {
        var refusal = Assert.Throws<ProofProfileException>(() => ProofProfileReleases.Parse(VERSION, Encoding.UTF8.GetBytes(body)))!;

        Assert.That(refusal.Fault, Is.AnyOf(ProofProfileFault.Fetch, ProofProfileFault.Digest));
    }

    #endregion

    #region Answer Tests

    // What GitHub does with the question: nothing at all, the headers and no more, a broken connection in the body.
    [TestCase("silent")]
    [TestCase("half")]
    [TestCase("broken")]
    public void AnAnswerThatDoesNotComeIsADownloadThatFailedTest(string kind)
    {
        using var client = new HttpClient(new Answering(kind));

        var fault = Assert.ThrowsAsync<ProofProfileException>(() => ProofProfileReleases.ArchivesAsync(VERSION, client, "http://127.0.0.1:9/release", CancellationToken.None, TimeSpan.FromMilliseconds(300)))!;

        Assert.That(fault.Fault, Is.EqualTo(ProofProfileFault.Fetch), "and no failure of the node nobody foresaw");
    }

    [Test]
    public void ACancelOfTheJobStaysACancelTest()
    {
        using var client = new HttpClient(new Answering("silent"));
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        Assert.That(() => ProofProfileReleases.ArchivesAsync(VERSION, client, "http://127.0.0.1:9/release", cancel.Token), Throws.InstanceOf<OperationCanceledException>());
    }

    #endregion

    #region Tools

    private static List<Dictionary<string, object>> Assets()
    {
        return
        [
            .. ASSETS.Select(name => new Dictionary<string, object>
            {
                ["name"] = $"lean-{VERSION}-{name}.tar.zst",
                ["browser_download_url"] = $"https://github.com/leanprover/lean4/releases/download/v{VERSION}/lean-{VERSION}-{name}.tar.zst",
                ["digest"] = DIGEST,
                ["size"] = 1000
            })
        ];
    }

    private static byte[] Body(List<Dictionary<string, object>> assets)
    {
        return JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { ["tag_name"] = "v" + VERSION, ["assets"] = assets });
    }

    #endregion

    #region Types

    /// <summary>GitHub as it answers on a bad day.</summary>
    private sealed class Answering(string kind) : HttpMessageHandler
    {
        /// <inheritdoc />
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (kind == "silent")
                await Task.Delay(Timeout.Infinite, cancellationToken);

            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StreamContent(new Halting(kind)) };
        }
    }

    /// <summary>A body that stops in the middle: it waits for ever, or its connection breaks.</summary>
    private sealed class Halting(string kind) : MemoryStream
    {
        /// <inheritdoc />
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (kind == "broken")
                throw new IOException("the connection was reset");

            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }

    #endregion
}
