using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests;

/// <summary>
/// The controller's third-party notices, held to what they are about: the read-eval-print loop
/// the pool runs, at the commit the tests build it from (the pins of the tests of the category
/// Lean), and the licence text they give whole, held to the hash they state for it.
/// </summary>
[TestFixture]
public sealed class ProofNoticesTests
{
    #region Constants

    private const string NOTICES = "THIRD-PARTY-NOTICES.txt";
    private const string HASH_LINE = "(SHA-256 of that file: ";
    private const string LICENCE_START = "                                 Apache License\n";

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
            Assert.That(notices, Does.Contain($"  1. Lean REPL (leanprover-community/repl) {tag}: Apache-2.0\n"));
            Assert.That(notices, Does.Contain($"Source:    https://github.com/leanprover-community/repl at {commit} (the tag {tag})\n"));
            Assert.That(notices, Does.Contain($"Text: https://raw.githubusercontent.com/leanprover-community/repl/{commit}/LICENSE\n"));
            Assert.That(Regex.Matches(notices, @"^\d+\. ", RegexOptions.Multiline), Has.Count.EqualTo(1), "one part");
        });
    }

    [Test]
    public void TheLicenceIsGivenWholeAndHeldToItsHashTest()
    {
        var notices = Notices();
        var start = notices.IndexOf(LICENCE_START, StringComparison.Ordinal);
        Assert.That(start, Is.GreaterThan(0), "the licence text is there");

        var licence = notices[start..^1];
        var stated = notices[(notices.IndexOf(HASH_LINE, StringComparison.Ordinal) + HASH_LINE.Length)..].Split(')')[0];

        Assert.Multiple(() =>
        {
            Assert.That(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(licence))), Is.EqualTo(stated));
            Assert.That(licence, Does.Contain("Version 2.0, January 2004").And.EndWith("limitations under the License.\n"));
            Assert.That(notices, Does.EndWith(licence + (char)10), "with a line after it");
            Assert.That(notices, Does.Not.Contain("\r"));
        });
    }

    #endregion

    #region Tools

    private static string Notices()
    {
        return File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), "AI", "OutWit.Controller.AI.Proof", NOTICES), new UTF8Encoding(false));
    }

    private static string Pin(string name)
    {
        var pins = File.ReadAllLines(Path.Combine(ProofTestPaths.TestsFolder(), "Lean", "Real", "pins.env"));
        return pins.Single(line => line.StartsWith(name + "=", StringComparison.Ordinal))[(name.Length + 1)..].Trim();
    }

    #endregion
}
