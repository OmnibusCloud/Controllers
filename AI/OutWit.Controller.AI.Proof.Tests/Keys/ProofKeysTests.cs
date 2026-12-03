using OutWit.Controller.AI.Proof.Model.Keys;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Keys;

/// <summary>
/// The challenge key and the confirmation key: every input they are made of changes them, a
/// boundary moved between two fields changes them, the order of the <c>open</c> entries changes
/// the challenge key, and the order of an axiom policy does not change the confirmation key.
/// </summary>
[TestFixture]
public sealed class ProofKeysTests
{
    #region Constants

    private const string PROFILE = "2ace03071f6e0ad0f9b5c6a1d4f2b3e9c8d7a6b5c4d3e2f1a0b9c8d7e6f5a4b3";
    private const string OTHER_PROFILE = "9a41d7c0e6f5a4b3c2d1e0f9a8b7c6d5e4f3a2b1c0d9e8f7a6b5c4d3e2f1a0b9";
    private const int ASSEMBLER = ProofLangAssembler.VERSION;
    private const string CHALLENGE = "theorem numina_04217 (x : Real) (h : 2 * x + 3 = 7) : x = 2 := by sorry";
    private const string EXPORT = "5c1e90ab5c1e90ab5c1e90ab5c1e90ab5c1e90ab5c1e90ab5c1e90ab5c1e90ab";
    private const string VERIFIER = "lake comparator 4.36.0";

    private static readonly string[] OPEN = ["Real", "scoped BigOperators"];
    private static readonly string[] STANDARD = ["propext", "Classical.choice", "Quot.sound"];

    #endregion

    #region Challenge Key Tests

    [Test]
    public void AChallengeKeyIsADigestOfItsInputsAlwaysTheSameTest()
    {
        var key = Challenge();

        Assert.Multiple(() =>
        {
            Assert.That(key, Does.Match("^[0-9a-f]{64}$"));
            Assert.That(Challenge(), Is.EqualTo(key), "a pure function");
            Assert.That(ProofKeys.ChallengeEncoding(PROFILE, ASSEMBLER, CHALLENGE, OPEN, ProofLangHeader.CHALLENGE_MAX_HEARTBEATS).Bytes()[0], Is.EqualTo(ProofKeys.ENCODING_VERSION));
            Assert.That(ProofKeys.ENCODING_VERSION, Is.EqualTo(1));
            Assert.That(ProofLangAssembler.VERSION, Is.EqualTo(2), "the assembled text's form, and the challenge's own");
        });
    }

    [Test]
    public void TheSameTextUnderOtherOpenEntriesHasAnotherKeyTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Challenge(open: ["Real"]), Is.Not.EqualTo(Challenge()));
            Assert.That(Challenge(open: []), Is.Not.EqualTo(Challenge()));
            Assert.That(Challenge(open: ["scoped BigOperators", "Real"]), Is.Not.EqualTo(Challenge()), "the entries' order is the order Lean reads them in");
            Assert.That(Challenge(open: ["Real scoped", "BigOperators"]), Is.Not.EqualTo(Challenge()), "the entries' boundaries are kept");
            Assert.That(Challenge(open: ["Real", "scoped BigOperators"]), Is.EqualTo(Challenge()), "the same entries, the same key");
        });
    }

    [Test]
    public void AnotherBudgetProfileOrAssemblerHasAnotherKeyTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Challenge(budget: 400_000), Is.Not.EqualTo(Challenge()), "another budget");
            Assert.That(Challenge(profile: OTHER_PROFILE), Is.Not.EqualTo(Challenge()), "another profile");
            Assert.That(Challenge(assembler: ASSEMBLER + 1), Is.Not.EqualTo(Challenge()), "another assembler");
            Assert.That(Challenge(challenge: CHALLENGE + " "), Is.Not.EqualTo(Challenge()), "another text");
        });
    }

    [Test]
    public void ABoundaryMovedBetweenTwoFieldsHasAnotherKeyTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofKeys.Challenge("ab", ASSEMBLER, "x", [], 1), Is.Not.EqualTo(ProofKeys.Challenge("a", ASSEMBLER, "bx", [], 1)));
            Assert.That(ProofKeys.Challenge(PROFILE, ASSEMBLER, "x", ["a"], 1), Is.Not.EqualTo(ProofKeys.Challenge(PROFILE, ASSEMBLER, "xa", [], 1)));
            Assert.That(ProofKeys.Challenge(PROFILE, ASSEMBLER, "x", ["ab"], 1), Is.Not.EqualTo(ProofKeys.Challenge(PROFILE, ASSEMBLER, "x", ["a", "b"], 1)));
            Assert.That(ProofKeys.Challenge(PROFILE, ASSEMBLER, "x", ["", ""], 1), Is.Not.EqualTo(ProofKeys.Challenge(PROFILE, ASSEMBLER, "x", [""], 1)), "an empty entry is an entry");
        });
    }

    [Test]
    public void TheEncodingIsPinnedTest()
    {
        // The bytes of a small key's encoding, written out: another encoding shows here, and is
        // another version of it.
        var bytes = ProofKeys.ChallengeEncoding("ab", 1, "x", ["N"], 200_000).Bytes();
        var expected = new byte[]
        {
            1,
            0, 0, 0, 15, (byte)'p', (byte)'r', (byte)'o', (byte)'o', (byte)'f', (byte)'.', (byte)'c', (byte)'h', (byte)'a', (byte)'l', (byte)'l', (byte)'e', (byte)'n', (byte)'g', (byte)'e',
            0, 0, 0, 2, (byte)'a', (byte)'b',
            0, 0, 0, 0, 0, 0, 0, 1,
            0, 0, 0, 1, (byte)'x',
            0, 0, 0, 1, 0, 0, 0, 1, (byte)'N',
            0, 0, 0, 0, 0, 3, 13, 64
        };

        Assert.That(bytes, Is.EqualTo(expected));
    }

    [Test]
    public void AKeyOfTextsBeyondAsciiIsTheirUtf8Test()
    {
        var real = ((char)0x211D).ToString();

        Assert.That(ProofKeys.Challenge(PROFILE, ASSEMBLER, $"theorem t (x : {real}) : x = x := by sorry", [], 1),
            Is.Not.EqualTo(ProofKeys.Challenge(PROFILE, ASSEMBLER, "theorem t (x : ?) : x = x := by sorry", [], 1)));
    }

    #endregion

    #region Confirmation Key Tests

    [Test]
    public void AConfirmationKeyChangesWithTheExportThePolicyAndTheVerifierTest()
    {
        var key = Confirmation();

        Assert.Multiple(() =>
        {
            Assert.That(key, Does.Match("^[0-9a-f]{64}$"));
            Assert.That(Confirmation(export: EXPORT.Replace('5', '6')), Is.Not.EqualTo(key), "another candidate's export");
            Assert.That(Confirmation(axioms: ["propext", "Classical.choice"]), Is.Not.EqualTo(key), "a narrower policy");
            Assert.That(Confirmation(axioms: []), Is.Not.EqualTo(key), "no axiom at all");
            Assert.That(Confirmation(axioms: [.. STANDARD, "Lean.ofReduceBool"]), Is.Not.EqualTo(key), "a wider policy");
            Assert.That(Confirmation(native: true), Is.Not.EqualTo(key), "native axioms allowed");
            Assert.That(Confirmation(verifier: "lake comparator 4.37.0"), Is.Not.EqualTo(key), "another verifier");
            Assert.That(Confirmation(challengeKey: Challenge(open: [])), Is.Not.EqualTo(key), "another challenge key");
        });
    }

    [Test]
    public void APolicyIsASetTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Confirmation(axioms: ["Quot.sound", "propext", "Classical.choice"]), Is.EqualTo(Confirmation()));
            Assert.That(Confirmation(axioms: [.. STANDARD, "propext"]), Is.EqualTo(Confirmation()));
        });
    }

    [Test]
    public void AChallengeKeyIsNeverAConfirmationKeyTest()
    {
        // The same texts in both encodings: the name each is written under keeps them apart.
        Assert.That(ProofKeys.Confirmation("a", "b", [], false, "c"), Is.Not.EqualTo(ProofKeys.Challenge("a", 0, "c", [], 0)));
    }

    [Test]
    public void AMissingInputIsRefusedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => ProofKeys.Challenge(null!, ASSEMBLER, CHALLENGE, OPEN, 1), Throws.ArgumentNullException);
            Assert.That(() => ProofKeys.Challenge(PROFILE, ASSEMBLER, CHALLENGE, null!, 1), Throws.ArgumentNullException);
            Assert.That(() => ProofKeys.Challenge(PROFILE, ASSEMBLER, CHALLENGE, [null!], 1), Throws.ArgumentNullException);
            Assert.That(() => ProofKeys.Confirmation(Challenge(), EXPORT, [null!], false, VERIFIER), Throws.ArgumentNullException);
            Assert.That(() => ProofKeys.Confirmation(Challenge(), EXPORT, STANDARD, false, null!), Throws.ArgumentNullException);
        });
    }

    #endregion

    #region Tools

    private static string Challenge(string profile = PROFILE, int assembler = ASSEMBLER, string challenge = CHALLENGE, string[]? open = null, long budget = ProofLangHeader.CHALLENGE_MAX_HEARTBEATS)
    {
        return ProofKeys.Challenge(profile, assembler, challenge, open ?? OPEN, budget);
    }

    private static string Confirmation(string? challengeKey = null, string export = EXPORT, string[]? axioms = null, bool native = false, string verifier = VERIFIER)
    {
        return ProofKeys.Confirmation(challengeKey ?? Challenge(), export, axioms ?? STANDARD, native, verifier);
    }

    #endregion
}
