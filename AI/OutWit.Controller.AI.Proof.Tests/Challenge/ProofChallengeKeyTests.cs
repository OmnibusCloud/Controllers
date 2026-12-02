using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Challenge;

/// <summary>
/// The challenge key: the same text under other <c>open</c> entries is another key, and so is
/// another profile, assembler, budget or order of the entries; the boundaries of the fields are
/// kept (a text split otherwise between two fields, an entry split in two, an empty entry); the
/// key of a challenge as the sanitizer accepted it uses the profile's budget, never an item's;
/// two fixed keys are what an independent encoding of the same fields gives; text that is not
/// well formed is refused.
/// </summary>
[TestFixture]
public sealed class ProofChallengeKeyTests
{
    #region Constants

    private static readonly string PROFILE = new('a', 64);
    private const string CHALLENGE = "theorem t (n : Nat) : n + 0 = n := by sorry";
    private const long BUDGET = 200_000;

    #endregion

    #region Key Tests

    [Test]
    public void TheSameTextUnderOtherOpenEntriesIsAnotherKeyTest()
    {
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE).Value!;
        var plain = ProofChallengeKey.Of(PROFILE, challenge);
        var opened = ProofChallengeKey.Of(PROFILE, challenge, [ProofLangSanitizer.Open("Nat").Value!]);
        var other = ProofChallengeKey.Of(PROFILE, challenge, [ProofLangSanitizer.Open("Real").Value!]);

        Assert.Multiple(() =>
        {
            Assert.That(opened.Value, Is.Not.EqualTo(plain.Value));
            Assert.That(other.Value, Is.Not.EqualTo(opened.Value));
            Assert.That(ProofChallengeKey.Of(PROFILE, challenge, [ProofLangSanitizer.Open("Nat").Value!]).Value, Is.EqualTo(opened.Value), "the same fields, the same key");
        });
    }

    [Test]
    public void EveryFieldIsPartOfTheKeyTest()
    {
        var key = Key(PROFILE, ProofChallengeKey.ASSEMBLER, CHALLENGE, ["Nat"], BUDGET);

        Assert.Multiple(() =>
        {
            Assert.That(Key(new string('b', 64), ProofChallengeKey.ASSEMBLER, CHALLENGE, ["Nat"], BUDGET), Is.Not.EqualTo(key), "another profile");
            Assert.That(Key(PROFILE, "proof-challenge-text/2", CHALLENGE, ["Nat"], BUDGET), Is.Not.EqualTo(key), "another assembler");
            Assert.That(Key(PROFILE, ProofChallengeKey.ASSEMBLER, CHALLENGE + " ", ["Nat"], BUDGET), Is.Not.EqualTo(key), "another text");
            Assert.That(Key(PROFILE, ProofChallengeKey.ASSEMBLER, CHALLENGE, ["Nat"], 400_000), Is.Not.EqualTo(key), "another budget");
        });
    }

    [Test]
    public void TheBoundariesOfTheFieldsAreKeptTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Key("ab", "c", CHALLENGE, [], BUDGET), Is.Not.EqualTo(Key("a", "bc", CHALLENGE, [], BUDGET)), "a text split otherwise between two fields");
            Assert.That(Key(PROFILE, ProofChallengeKey.ASSEMBLER, "x", ["y"], BUDGET), Is.Not.EqualTo(Key(PROFILE, ProofChallengeKey.ASSEMBLER, "xy", [], BUDGET)), "the challenge and an entry");
            Assert.That(Key(PROFILE, ProofChallengeKey.ASSEMBLER, CHALLENGE, ["Nat Real"], BUDGET), Is.Not.EqualTo(Key(PROFILE, ProofChallengeKey.ASSEMBLER, CHALLENGE, ["Nat", "Real"], BUDGET)),
                "one entry of two names is not two entries");
            Assert.That(Key(PROFILE, ProofChallengeKey.ASSEMBLER, CHALLENGE, [""], BUDGET), Is.Not.EqualTo(Key(PROFILE, ProofChallengeKey.ASSEMBLER, CHALLENGE, [], BUDGET)), "an empty entry is an entry");
        });
    }

    [Test]
    public void TheOrderOfTheEntriesCountsTest()
    {
        Assert.That(Key(PROFILE, ProofChallengeKey.ASSEMBLER, CHALLENGE, ["Nat", "Real"], BUDGET),
            Is.Not.EqualTo(Key(PROFILE, ProofChallengeKey.ASSEMBLER, CHALLENGE, ["Real", "Nat"], BUDGET)));
    }

    [Test]
    public void TheKeyOfAnAcceptedChallengeUsesTheProfilesBudgetTest()
    {
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE).Value!;
        var key = ProofChallengeKey.Of(PROFILE, challenge, [ProofLangSanitizer.Open("Nat").Value!, ProofLangSanitizer.Open("scoped BigOperators").Value!]);

        Assert.Multiple(() =>
        {
            Assert.That(key.Budget, Is.EqualTo(ProofLangHeader.CHALLENGE_MAX_HEARTBEATS));
            Assert.That(key.Assembler, Is.EqualTo(ProofChallengeKey.ASSEMBLER));
            Assert.That(key.Open, Is.EqualTo(new[] { "Nat", "scoped BigOperators" }));
            Assert.That(key.Value, Is.EqualTo(Key(PROFILE, ProofChallengeKey.ASSEMBLER, CHALLENGE, ["Nat", "scoped BigOperators"], ProofLangHeader.CHALLENGE_MAX_HEARTBEATS)));
        });
    }

    [Test]
    public void TheKeyIsWhatAnIndependentEncodingGivesTest()
    {
        // Computed apart from this code: the name of the encoding and each text as an eight-byte little-endian length and its UTF-8 bytes, the count of the entries, the budget.
        Assert.Multiple(() =>
        {
            Assert.That(Key(PROFILE, "proof-challenge-text/1", CHALLENGE, ["Nat", "scoped BigOperators"], BUDGET),
                Is.EqualTo("eb57ccf779c9d0e15c8adf072e28d3c03fe74a2cd6e79b0df978c93b2579b8b6"));
            Assert.That(Key(PROFILE, "proof-challenge-text/1", "theorem t (x : " + (char)0x211D + ") : x = x := by sorry", [], BUDGET),
                Is.EqualTo("d8dcd4d5d326d5292a593f0052c497cff48c4554fa1b76ee102c3caecb3f1941"));
            Assert.That(ProofChallengeKey.Of(PROFILE, ProofChallengeKey.ASSEMBLER, CHALLENGE, [], BUDGET).Value, Does.Match("^[0-9a-f]{64}$"));
        });
    }

    [Test]
    public void TextThatIsNotWellFormedIsRefusedTest()
    {
        var half = "theorem t : True := by sorry" + (char)0xD800;

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentException>(() => ProofChallengeKey.Of(PROFILE, ProofChallengeKey.ASSEMBLER, half, [], BUDGET));
            Assert.Throws<ArgumentNullException>(() => ProofChallengeKey.Of(PROFILE, ProofChallengeKey.ASSEMBLER, CHALLENGE, [null!], BUDGET));
        });
    }

    #endregion

    #region Tools

    private static string Key(string profile, string assembler, string challenge, IReadOnlyList<string> open, long budget)
    {
        return ProofChallengeKey.Of(profile, assembler, challenge, open, budget).Value;
    }

    #endregion
}
