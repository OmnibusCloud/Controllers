using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Challenge;

/// <summary>
/// The text a challenge is elaborated in alone: the profile's imports, the profile's budget of a
/// challenge whatever an item's is, the profile's namespaces and then the item's entries, the
/// challenge inside the controller's namespace and then at the top level, each with a line feed
/// behind it, as an item's text has the copy before the solution; the controller's module is not
/// imported; a header that names no plain module is refused.
/// </summary>
[TestFixture]
public sealed class ProofChallengeTextTests
{
    #region Constants

    private const string CHALLENGE = "theorem t (n : Nat) : n + 0 = n := by sorry";

    #endregion

    #region Text Tests

    [Test]
    public void TheChallengeStandsAloneUnderTheProfilesBudgetTest()
    {
        var header = new ProofLangHeader { Imports = ["Mathlib"], Open = ["BigOperators"], MaxHeartbeats = 1_000 };
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE).Value!;
        var open = new[] { ProofLangSanitizer.Open("Nat").Value!, ProofLangSanitizer.Open("scoped Real").Value! };

        var text = ProofChallengeText.Assemble(header, challenge, open, out var importLines);

        Assert.Multiple(() =>
        {
            Assert.That(text, Is.EqualTo("import Mathlib\nset_option maxHeartbeats 200000\nopen BigOperators\nopen Nat\nopen scoped Real\n"
                + "namespace WitProofChallenge\n" + CHALLENGE + "\nend WitProofChallenge\n" + CHALLENGE + "\n"));
            Assert.That(importLines, Is.EqualTo(1));
            Assert.That(text.Split('\n'), Does.Not.Contain("import " + ProofLangPrelude.MODULE), "the controller's module is not imported");
            Assert.That(text, Does.Not.Contain(ProofLangPrelude.MEASURE).And.Not.Contain(ProofLangPrelude.REPORT), "and nothing is measured");
            Assert.That(text, Does.Not.Contain("1000"), "never the item's budget");
        });
    }

    [Test]
    public void TheChallengesTheoremStandsAfterWhatASolutionStandsAfterTest()
    {
        // What Lean makes of a statement can depend on the declarations before it: those before the
        // challenge's theorem here are those before the solution in the item's text.
        var header = new ProofLangHeader { Imports = ["Mathlib"], Open = ["BigOperators"], MaxHeartbeats = 400_000 };
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE).Value!;
        var open = new[] { ProofLangSanitizer.Open("Nat").Value! };
        var solution = ProofLangSanitizer.Solution(challenge, "theorem t (n : Nat) : n + 0 = n := rfl").Value!;

        var alone = ProofChallengeText.Assemble(header, challenge, open, out _).Split('\n');
        var item = ProofLangAssembler.Assemble(header, solution, open).Text.Split('\n');

        Assert.That(Before(alone, CHALLENGE), Is.EqualTo(Before(item, solution.Text)));
    }

    [Test]
    public void AChallengeEndingWithALineFeedGetsNoSecondTest()
    {
        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = 200_000 };
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE + "\n").Value!;

        var text = ProofChallengeText.Assemble(header, challenge, null, out _);

        Assert.That(text, Does.EndWith(":= by sorry\n").And.Not.Contain("\n\n"));
    }

    [Test]
    public void AHeaderThatNamesNoModuleIsRefusedTest()
    {
        var header = new ProofLangHeader { Imports = ["Mathlib\nimport Evil"], MaxHeartbeats = 200_000 };
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE).Value!;

        Assert.Throws<ArgumentException>(() => ProofChallengeText.Assemble(header, challenge, null, out _));
    }

    #endregion

    #region Tools

    /// <summary>The declarations, namespaces and opened entries before the last line of a text that is the given one: imports, budgets and the measuring commands left out.</summary>
    private static List<string> Before(string[] lines, string line)
    {
        return [.. lines.Take(Array.LastIndexOf(lines, line))
            .Where(entry => !entry.StartsWith("import ", StringComparison.Ordinal) && !entry.StartsWith("set_option ", StringComparison.Ordinal) && !entry.StartsWith('#'))];
    }

    #endregion
}
