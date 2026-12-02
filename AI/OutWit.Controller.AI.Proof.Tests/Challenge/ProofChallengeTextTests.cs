using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Challenge;

/// <summary>
/// The text a challenge is elaborated in alone: the profile's imports, the profile's budget of a
/// challenge whatever an item's is, the profile's namespaces and then the item's entries, the
/// challenge at the top level with a line feed behind it; nothing of the controller's own; a
/// header that names no plain module is refused.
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
            Assert.That(text, Is.EqualTo("import Mathlib\nset_option maxHeartbeats 200000\nopen BigOperators\nopen Nat\nopen scoped Real\n" + CHALLENGE + "\n"));
            Assert.That(importLines, Is.EqualTo(1));
            Assert.That(text, Does.Not.Contain(ProofLangPrelude.MODULE), "nothing of the controller's own");
            Assert.That(text, Does.Not.Contain("1000"), "never the item's budget");
        });
    }

    [Test]
    public void AChallengeEndingWithALineFeedGetsNoSecondTest()
    {
        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = 200_000 };
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE + "\n").Value!;

        var text = ProofChallengeText.Assemble(header, challenge, null, out _);

        Assert.That(text, Does.EndWith(":= by sorry\n").And.Not.EndWith("\n\n"));
    }

    [Test]
    public void AHeaderThatNamesNoModuleIsRefusedTest()
    {
        var header = new ProofLangHeader { Imports = ["Mathlib\nimport Evil"], MaxHeartbeats = 200_000 };
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE).Value!;

        Assert.Throws<ArgumentException>(() => ProofChallengeText.Assemble(header, challenge, null, out _));
    }

    #endregion
}
