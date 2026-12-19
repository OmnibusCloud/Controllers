using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests;

/// <summary>
/// The controller's third-party notices, held to what they are about: the read-eval-print loop
/// the pool runs, whose sources the assembly carries, at the commit the tests build it from too (the
/// pins of the tests of the category Lean), the zstd library beside the controller, and the licence
/// texts they give whole, each held to the hash they state for it.
/// </summary>
[TestFixture]
public sealed class ProofNoticesTests
{
    #region Constants

    private const string NOTICES = "THIRD-PARTY-NOTICES.txt";
    private const string HASH_LINE = "(SHA-256 of that file: ";
    private const string RULE = "\n================================================================================\n";

    #endregion

    #region Tests

    [Test]
    public void TheNoticesNameTheLoopAtItsPinnedCommitTest()
    {
        var notices = Notices();
        var commit = Pin("REPL_COMMIT");
        var tag = Pin("REPL_TAG");

        Assert.Multiple(() =>
        {
            Assert.That(notices, Does.StartWith("THIRD-PARTY NOTICES\nThe module of the OmnibusCloud Proof controller\n"));
            Assert.That(commit, Does.Match("^[0-9a-f]{40}$"));
            Assert.That(commit, Is.EqualTo(ProofProfileLoopSource.COMMIT), "the sources the assembly carries are from the commit the tests build the loop from");
            Assert.That(tag, Is.EqualTo(ProofProfileLoopSource.TAG));
            Assert.That(notices, Does.Contain($"  1. Lean REPL (leanprover-community/repl) {tag}: Apache-2.0\n"));
            Assert.That(notices, Does.Contain($"Source:    https://github.com/leanprover-community/repl at {commit} (the tag {tag})\n"));
            Assert.That(notices, Does.Contain($"Text: https://raw.githubusercontent.com/leanprover-community/repl/{commit}/LICENSE\n"));
            Assert.That(Regex.Matches(notices, @"^\d+\. ", RegexOptions.Multiline), Has.Count.EqualTo(3), "three parts");
        });
    }

    [Test]
    public void EveryLicenceIsGivenWholeAndHeldToItsHashTest()
    {
        var notices = Notices();

        // A part's text stands between the line of its hash and the next part, or the end.
        var texts = notices.Split(HASH_LINE).Skip(1)
            .Select(part => (Stated: part.Split(')')[0], Text: part[(part.IndexOf("\n\n", StringComparison.Ordinal) + 2)..].Split(RULE)[0]))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(texts, Has.Count.EqualTo(3));
            foreach (var (stated, text) in texts)
                Assert.That(Digest(text), Is.EqualTo(stated), text[..60]);

            Assert.That(texts[0].Text, Does.Contain("Version 2.0, January 2004").And.EndWith("limitations under the License.\n"));
            Assert.That(texts[0].Text, Is.EqualTo(Encoding.UTF8.GetString(ProofProfileLoopSource.Read("LICENSE"))), "the licence the assembly carries with the sources");
            Assert.That(texts[1].Text, Does.StartWith("MIT License\n"));
            Assert.That(texts[2].Text, Does.StartWith("BSD License\n").And.Contain("Zstandard"));
            Assert.That(notices, Does.Not.Contain("\r"));
        });
    }

    [Test]
    public void TheNoticesNameTheGitANodeFetchesFromItsPublisherTest()
    {
        var url = ProofProfilePins.Git(ProofProfilePlatforms.WIN_X64)!.Archive.Url;

        Assert.Multiple(() =>
        {
            Assert.That(Notices(), Does.Contain($"https://github.com/git-for-windows/git/releases/tag/v{ProofProfilePins.GIT_VERSION}, GPL-2.0"));
            Assert.That(url, Does.StartWith($"https://github.com/git-for-windows/git/releases/download/v{ProofProfilePins.GIT_VERSION}/"));
            Assert.That(Notices(), Does.Contain(Path.GetFileName(url).Split('-')[0] + " " + Path.GetFileName(url).Split('-')[1] + ","), "MinGit and its version");
        });
    }

    [Test]
    public void TheNoticesNameTheZstdLibraryAtTheReferencedVersionTest()
    {
        var model = Project("OutWit.Controller.AI.Proof.Model");
        var controller = Project("OutWit.Controller.AI.Proof");
        var version = Regex.Match(model, "Include=\"ZstdSharp.Port\" Version=\"([^\"]+)\"").Groups[1].Value;

        Assert.Multiple(() =>
        {
            Assert.That(Notices(), Does.Contain($"  2. ZstdSharp.Port {version}: MIT\n"));
            Assert.That(controller, Does.Contain("<ControllerModuleAssembly Include=\"ZstdSharp\" />"), "the module carries the library the notices name");
            Assert.That(Regex.Matches(controller, "<ControllerModuleAssembly "), Has.Count.EqualTo(1), "and no other of others");
        });
    }

    #endregion

    #region Tools

    private static string Notices()
    {
        return File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), "Proof", "OutWit.Controller.AI.Proof", NOTICES), new UTF8Encoding(false));
    }

    private static string Project(string name)
    {
        return File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), "Proof", name, name + ".csproj"));
    }

    private static string Digest(string text)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    private static string Pin(string name)
    {
        var pins = File.ReadAllLines(Path.Combine(ProofTestPaths.TestsFolder(), "Lean", "Real", "pins.env"));
        return pins.Single(line => line.StartsWith(name + "=", StringComparison.Ordinal))[(name.Length + 1)..].Trim();
    }

    #endregion
}
