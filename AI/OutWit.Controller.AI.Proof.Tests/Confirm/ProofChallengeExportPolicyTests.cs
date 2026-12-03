using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Keys;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Confirm;

/// <summary>
/// A challenge's export per axiom policy: the model's challenge export key is the challenge key and
/// the policy (a set: its order and repeats do not count, <c>sorryAx</c> never does, nor do the axioms
/// of a native evaluation, which no comparator is told of; whether the job allows those does), pinned
/// to its encoding and apart from every other key; a set of
/// challenges is exported once for each challenge and policy, so two policies give two exports and
/// one policy one; the export's targets and the comparator's configuration name the policy's axioms
/// in one order, the standard three first.
/// </summary>
[TestFixture]
public sealed class ProofChallengeExportPolicyTests
{
    #region Constants

    private const string CHALLENGE_KEY = "2ace03071f6e0ad0f9b5c6a1d4f2b3e9c8d7a6b5c4d3e2f1a0b9c8d7e6f5a4b3";
    private const string CHALLENGE = "theorem t (n : Nat) : n + 0 = n := by sorry";

    private static readonly string[] STANDARD = ["propext", "Classical.choice", "Quot.sound"];

    #endregion

    #region Key Tests

    [Test]
    public void TheChallengeExportKeyChangesWithThePolicyTest()
    {
        var key = ProofKeys.ChallengeExport(CHALLENGE_KEY, STANDARD, false);

        Assert.Multiple(() =>
        {
            Assert.That(key, Does.Match("^[0-9a-f]{64}$"));
            Assert.That(ProofKeys.ChallengeExport(CHALLENGE_KEY, STANDARD, false), Is.EqualTo(key), "a pure function");
            Assert.That(ProofKeys.ChallengeExport(CHALLENGE_KEY, ["Quot.sound", "propext", "Classical.choice", "propext"], false), Is.EqualTo(key), "a policy is a set");
            Assert.That(ProofKeys.ChallengeExport(CHALLENGE_KEY, ["propext", "Quot.sound"], false), Is.Not.EqualTo(key), "a narrower policy");
            Assert.That(ProofKeys.ChallengeExport(CHALLENGE_KEY, [.. STANDARD, "Lean.ofReduceBool"], false), Is.Not.EqualTo(key), "a wider policy");
            Assert.That(ProofKeys.ChallengeExport(CHALLENGE_KEY, [], false), Is.Not.EqualTo(key), "no axiom at all");
            Assert.That(ProofKeys.ChallengeExport(CHALLENGE_KEY, STANDARD, true), Is.Not.EqualTo(key), "native axioms allowed");
            Assert.That(ProofKeys.ChallengeExport(CHALLENGE_KEY.Replace('2', '3'), STANDARD, false), Is.Not.EqualTo(key), "another challenge");
        });
    }

    [Test]
    public void TheChallengeExportKeysEncodingIsPinnedTest()
    {
        // The bytes of a small key's encoding, written out: another encoding shows here.
        var bytes = ProofKeys.ChallengeExportEncoding("ab", ["b", "a", "b"], true).Bytes();
        var name = "proof.challenge_export".Select(character => (byte)character);
        var expected = new byte[] { 1, 0, 0, 0, 22 }.Concat(name)
            .Concat(new byte[] { 0, 0, 0, 2, (byte)'a', (byte)'b' })
            .Concat(new byte[] { 0, 0, 0, 2, 0, 0, 0, 1, (byte)'a', 0, 0, 0, 1, (byte)'b' })
            .Concat(new byte[] { 1 });

        Assert.That(bytes, Is.EqualTo(expected.ToArray()));
    }

    [Test]
    public void AChallengeExportKeyIsNoOtherKindOfKeyTest()
    {
        // The same fields under the three names: the name each key is written under keeps them apart.
        var export = ProofKeys.ChallengeExport("a", [], false);

        Assert.Multiple(() =>
        {
            Assert.That(export, Is.Not.EqualTo(ProofKeys.Confirmation("a", "", [], false, "")));
            Assert.That(export, Is.Not.EqualTo(ProofKeys.Challenge("a", 0, "", [], 0)));
            Assert.That(() => ProofKeys.ChallengeExport(null!, STANDARD, false), Throws.ArgumentNullException);
            Assert.That(() => ProofKeys.ChallengeExport(CHALLENGE_KEY, [null!], false), Throws.ArgumentNullException);
        });
    }

    #endregion

    #region Policy Tests

    [Test]
    public void ThePolicyLeavesSorryOutAndOrdersItsAxiomsTest()
    {
        var policy = ProofConfirmPolicy.Of(["Zeta.ax", "Quot.sound", "sorryAx", "propext", "Classical.choice", "propext", "Acme.ax"], allowNative: true);

        Assert.Multiple(() =>
        {
            Assert.That(policy.Axioms, Is.EqualTo(new[] { "Acme.ax", "Classical.choice", "Quot.sound", "Zeta.ax", "propext" }), "a set, by its bytes, without sorryAx");
            Assert.That(policy.Ordered, Is.EqualTo(new[] { "propext", "Quot.sound", "Classical.choice", "Acme.ax", "Zeta.ax" }), "the standard three in the comparator's order, then by name");
            Assert.That(policy.AllowNative, Is.True);
            Assert.That(ProofConfirmPolicy.Of([.. STANDARD, ProofAxioms.SORRY], false).ChallengeExportKey(CHALLENGE_KEY), Is.EqualTo(ProofConfirmPolicy.STANDARD.ChallengeExportKey(CHALLENGE_KEY)),
                "sorryAx is permitted by no policy, so naming it makes no other export");
            Assert.That(ProofConfirmPolicy.STANDARD.ChallengeExportKey(CHALLENGE_KEY), Is.EqualTo(ProofKeys.ChallengeExport(CHALLENGE_KEY, STANDARD, false)));
            Assert.That(() => ProofConfirmPolicy.Of([null!], false), Throws.ArgumentNullException);
        });
    }

    [TestCase("Lean.ofReduceBool")]
    [TestCase("Lean.ofReduceNat")]
    [TestCase("Lean.trustCompiler")]
    [TestCase("my_fact._native.native_decide.ax_1")]
    public void AnAxiomOfANativeEvaluationIsNeverPassedToTheComparatorTest(string axiom)
    {
        var named = ProofConfirmPolicy.Of([.. STANDARD, axiom], allowNative: false);
        var allowed = ProofConfirmPolicy.Of([.. STANDARD, axiom], allowNative: true);

        Assert.Multiple(() =>
        {
            Assert.That(ProofConfirmPolicy.IsNative(axiom), Is.True);
            Assert.That(named.Axioms, Is.EqualTo(ProofConfirmPolicy.STANDARD.Axioms), "naming it permits nothing");
            Assert.That(allowed.Axioms, Is.EqualTo(ProofConfirmPolicy.STANDARD.Axioms), "the job's leave is not the comparator's");
            Assert.That(ProofConfirmRun.Configuration(Request(allowed)), Does.Not.Contain(axiom));
            Assert.That(ProofCheckExports.Targets("t", allowed.Set), Does.Not.Contain(axiom));
        });
    }

    [TestCase("propext")]
    [TestCase("Acme.native")]
    [TestCase("Acme._native_like.ax")]
    public void AnotherAxiomIsNotANativeOneTest(string axiom)
    {
        Assert.That(ProofConfirmPolicy.IsNative(axiom), Is.False);
    }

    [Test]
    public void AnEmptyPolicyPermitsNoAxiomTest()
    {
        var policy = ProofConfirmPolicy.Of([], false);

        Assert.Multiple(() =>
        {
            Assert.That(policy.Axioms, Is.Empty);
            Assert.That(ProofCheckExports.Targets("t", policy.Set), Is.EqualTo(new[] { "t" }.Concat(ProofCheckExports.PRIMITIVES)), "no axiom and no quotient among the targets");
            Assert.That(ProofConfirmRun.Configuration(Request(policy)), Does.Contain("\"permitted_axioms\":[]"));
        });
    }

    [Test]
    public void TheExportsTargetsAndTheComparatorNameThePolicysAxiomsInOneOrderTest()
    {
        var policy = ProofConfirmPolicy.Of(["Acme.ax", .. STANDARD], false);

        var targets = ProofCheckExports.Targets("t", policy.Set);
        var configuration = ProofConfirmRun.Configuration(Request(policy));

        Assert.Multiple(() =>
        {
            Assert.That(targets.Where(policy.Set.Contains), Is.EqualTo(policy.Ordered), "the export's axioms in the policy's order");
            Assert.That(configuration, Is.EqualTo("{\"challenge_module\":\"Challenge\",\"solution_module\":\"Solution\",\"theorem_names\":[\"t\"],"
                + "\"permitted_axioms\":[\"propext\",\"Quot.sound\",\"Classical.choice\",\"Acme.ax\"],\"enable_nanoda\":false}"));
        });
    }

    #endregion

    #region Set Tests

    [Test]
    public void TwoPoliciesGiveTwoExportsAndOnePolicyOneTest()
    {
        var narrow = ProofConfirmPolicy.Of(["propext", "Quot.sound"], false);
        var requests = new[]
        {
            Challenge(ProofConfirmPolicy.STANDARD, "a"),
            Challenge(ProofConfirmPolicy.Of(["Quot.sound", "Classical.choice", "propext"], false), "b"),
            Challenge(narrow, "c"),
            Challenge(ProofConfirmPolicy.STANDARD, "d")
        };

        var once = ProofChallengeExport.Once(requests);
        var standardOnly = ProofChallengeExport.Once([requests[0], requests[1], requests[3]]);

        Assert.Multiple(() =>
        {
            Assert.That(once.Select(request => request.Folder), Is.EqualTo(new[] { "a", "c" }), "the first of each export key, in the set's order");
            Assert.That(once.Select(request => request.ExportKey).Distinct(), Has.Exactly(2).Items);
            Assert.That(standardOnly, Has.Exactly(1).Items, "one policy, one export");
            Assert.That(requests.Select(request => request.Key).Distinct(), Has.Exactly(1).Items, "all of one challenge key");
            Assert.That(ProofCheckExports.Targets("t", narrow.Set), Is.Not.EqualTo(ProofCheckExports.Targets("t", ProofConfirmPolicy.STANDARD.Set)), "two policies, two sets of targets");
        });
    }

    #endregion

    #region Tools

    private static ProofChallengeRequest Challenge(ProofConfirmPolicy policy, string folder)
    {
        return new ProofChallengeRequest
        {
            Key = CHALLENGE_KEY,
            Header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = ProofLangHeader.CHALLENGE_MAX_HEARTBEATS },
            Challenge = ProofLangSanitizer.Challenge(CHALLENGE).Value!,
            Folder = folder,
            Policy = policy
        };
    }

    private static ProofConfirmRequest Request(ProofConfirmPolicy policy)
    {
        var export = new ProofConfirmExport { Path = "x", Sha256 = new string('0', 64), Bytes = 1 };
        return new ProofConfirmRequest
        {
            Folder = "f",
            Theorem = "t",
            ChallengeKey = CHALLENGE_KEY,
            Policy = policy,
            Solution = export,
            Challenge = export,
            ChallengeExportKey = policy.ChallengeExportKey(CHALLENGE_KEY)
        };
    }

    #endregion
}
