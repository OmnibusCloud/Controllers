using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Model.Keys;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Challenge;

/// <summary>
/// The challenge key the challenge exports are made by: the model's challenge key over the
/// profile's digest, the assembler's version, the challenge as the sanitizer accepted it, the
/// item's entries in order and the profile's budget of a challenge, never an item's; the same
/// text under other <c>open</c> entries is another key, and the same text and entries are one.
/// </summary>
[TestFixture]
public sealed class ProofChallengeExportTests
{
    #region Constants

    private static readonly string PROFILE = new('a', 64);
    private const string CHALLENGE = "theorem t (n : Nat) : n + 0 = n := by sorry";

    #endregion

    #region Key Tests

    [Test]
    public void TheKeyIsTheModelsChallengeKeyOfTheItemsFieldsTest()
    {
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE).Value!;
        var open = new[] { ProofLangSanitizer.Open("Nat").Value!, ProofLangSanitizer.Open("scoped BigOperators").Value! };

        var key = ProofChallengeExport.Key(PROFILE, challenge, open);

        Assert.Multiple(() =>
        {
            Assert.That(key, Is.EqualTo(ProofKeys.Challenge(PROFILE, ProofLangAssembler.VERSION, CHALLENGE, ["Nat", "scoped BigOperators"], ProofLangHeader.CHALLENGE_MAX_HEARTBEATS)));
            Assert.That(key, Is.Not.EqualTo(ProofKeys.Challenge(PROFILE, ProofLangAssembler.VERSION, CHALLENGE, ["Nat", "scoped BigOperators"], 400_000)), "the profile's budget, never another");
            Assert.That(key, Does.Match("^[0-9a-f]{64}$"));
        });
    }

    [Test]
    public void TheSameTextUnderOtherOpenEntriesIsAnotherKeyTest()
    {
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE).Value!;

        var plain = ProofChallengeExport.Key(PROFILE, challenge);
        var opened = ProofChallengeExport.Key(PROFILE, challenge, [ProofLangSanitizer.Open("Nat").Value!]);
        var again = ProofChallengeExport.Key(PROFILE, ProofLangSanitizer.Challenge(CHALLENGE).Value!, [ProofLangSanitizer.Open("Nat").Value!]);
        var reordered = ProofChallengeExport.Key(PROFILE, challenge, [ProofLangSanitizer.Open("Real").Value!, ProofLangSanitizer.Open("Nat").Value!]);
        var ordered = ProofChallengeExport.Key(PROFILE, challenge, [ProofLangSanitizer.Open("Nat").Value!, ProofLangSanitizer.Open("Real").Value!]);

        Assert.Multiple(() =>
        {
            Assert.That(opened, Is.Not.EqualTo(plain));
            Assert.That(again, Is.EqualTo(opened), "the same fields, the same key");
            Assert.That(reordered, Is.Not.EqualTo(ordered), "the entries' order counts");
            Assert.That(ProofChallengeExport.Key(new string('b', 64), challenge), Is.Not.EqualTo(plain), "another profile");
        });
    }

    #endregion
}
