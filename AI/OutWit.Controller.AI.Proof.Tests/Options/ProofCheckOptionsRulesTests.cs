using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Tests.Options;

/// <summary>
/// The rules of a <c>check</c> run's options: the numbers of the contract, each rule's refusal and
/// the honest values it lets through, the copy a preflight reads with, and the options as a run
/// states them.
/// </summary>
[TestFixture]
public sealed class ProofCheckOptionsRulesTests
{
    #region Sources

    private static IEnumerable<TestCaseData> OutOfRange()
    {
        yield return Case("max_heartbeats above", options => options.MaxHeartbeats = 2_000_001, "'max_heartbeats' must be between 1 and 2000000");
        yield return Case("max_heartbeats below", options => options.MaxHeartbeats = -1, "'max_heartbeats' must be between 1 and 2000000");
        yield return Case("hard_cap_s above", options => options.HardCapSeconds = 601, "'hard_cap_s' must be between 1 and 600");
        yield return Case("hard_cap_s below", options => options.HardCapSeconds = -1, "'hard_cap_s' must be between 1 and 600");
        yield return Case("permitted_axioms too many", options => options.PermittedAxioms = [.. Enumerable.Range(0, 65).Select(index => $"Axiom.n{index}")], "'permitted_axioms' must be a list of at most 64 Lean names");
        yield return Case("permitted_axioms no name", options => options.PermittedAxioms = ["propext", "not a name"], "'permitted_axioms' must be a list of at most 64 Lean names");
        yield return Case("permitted_axioms a keyword", options => options.PermittedAxioms = ["theorem"], "'permitted_axioms' must be a list of at most 64 Lean names");
        yield return Case("permitted_axioms null", options => options.PermittedAxioms = null!, "'permitted_axioms' must be a list of at most 64 Lean names");
        yield return Case("confirm undefined", options => options.Confirm = (ProofConfirm)7, "'confirm' must be all or sample");
        yield return Case("confirm_rate above", options => options.ConfirmRate = 1.01, "'confirm_rate' must be between 0 and 1");
        yield return Case("confirm_rate no number", options => options.ConfirmRate = double.NaN, "'confirm_rate' must be between 0 and 1");
        yield return Case("recheck_rate below", options => options.RecheckRate = -0.01, "'recheck_rate' must be between 0 and 1");
        yield return Case("recheck_rate no number", options => options.RecheckRate = double.NaN, "'recheck_rate' must be between 0 and 1");
    }

    private static IEnumerable<TestCaseData> InRange()
    {
        yield return Case("max_heartbeats at its bounds", options => options.MaxHeartbeats = 2_000_000, "");
        yield return Case("max_heartbeats least", options => options.MaxHeartbeats = 1, "");
        yield return Case("hard_cap_s at its bound", options => options.HardCapSeconds = 600, "");
        yield return Case("no axiom at all", options => options.PermittedAxioms = [], "");
        yield return Case("sixty-four names", options => options.PermittedAxioms = [.. Enumerable.Range(0, 64).Select(index => $"Axiom.n{index}")], "");
        yield return Case("sorryAx named", options => options.PermittedAxioms = ["sorryAx"], "");
        yield return Case("a native axiom named", options => options.PermittedAxioms = ["Lean.ofReduceBool"], "");
        yield return Case("sample at nothing", options => (options.Confirm, options.ConfirmRate) = (ProofConfirm.Sample, 0), "");
        yield return Case("recheck nothing", options => options.RecheckRate = 0, "");
        yield return Case("recheck everything", options => options.RecheckRate = 1, "");
    }

    #endregion

    #region Constant Tests

    [Test]
    public void DefaultsAndCeilingsAreTheNumbersOfTheContractTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofCheckOptionsRules.DEFAULT_PROFILE, Is.EqualTo("lean-4.36.0-mathlib-fc4f59e5"));
            Assert.That((ProofCheckOptionsRules.DEFAULT_MAX_HEARTBEATS, ProofCheckOptionsRules.MAX_HEARTBEATS), Is.EqualTo((200_000L, 2_000_000L)));
            Assert.That((ProofCheckOptionsRules.DEFAULT_HARD_CAP_SECONDS, ProofCheckOptionsRules.MAX_HARD_CAP_SECONDS), Is.EqualTo((60, 600)));
            Assert.That((ProofCheckOptionsRules.DEFAULT_CONFIRM_RATE, ProofCheckOptionsRules.DEFAULT_RECHECK_RATE), Is.EqualTo((1d, 0.02d)));
            Assert.That((ProofCheckOptionsRules.MIN_RATE, ProofCheckOptionsRules.MAX_RATE), Is.EqualTo((0d, 1d)));
        });
    }

    [Test]
    public void NewOptionsAreNotSetButWhereZeroIsAValueTest()
    {
        var options = new ProofCheckOptionsData();

        Assert.Multiple(() =>
        {
            Assert.That((options.Profile, options.MaxHeartbeats, options.HardCapSeconds, options.AllowNative, options.Confirm), Is.EqualTo(("", 0L, 0, false, ProofConfirm.All)));
            Assert.That(options.PermittedAxioms, Is.EqualTo(ProofAxioms.STANDARD), "an empty list is a policy of its own: no axiom at all");
            Assert.That((options.ConfirmRate, options.RecheckRate), Is.EqualTo((1d, 0.02d)), "0 is a share of its own");
            Assert.That(ProofCheckOptionsRules.Check(options), Is.Empty);
        });
    }

    #endregion

    #region Check Tests

    [TestCaseSource(nameof(OutOfRange))]
    public void AnOptionOutOfRangeIsNamedTest(Action<ProofCheckOptionsData> change, string problem)
    {
        var options = new ProofCheckOptionsData();
        change(options);

        Assert.Multiple(() =>
        {
            Assert.That(ProofCheckOptionsRules.Check(options), Is.EqualTo(new[] { problem }));
            Assert.That(ProofCheckOptionsRules.Check(ProofCheckOptionsRules.Readable(options)), Is.Empty, "the readable copy is in range");
            Assert.That(() => ProofCheckOptionsRules.Resolve(options), Throws.Nothing, "a stranger's options never throw");
        });
    }

    [TestCaseSource(nameof(InRange))]
    public void AnOptionInRangePassesTest(Action<ProofCheckOptionsData> change, string problem)
    {
        var options = new ProofCheckOptionsData();
        change(options);

        Assert.Multiple(() =>
        {
            Assert.That(ProofCheckOptionsRules.Check(options), Is.Empty, problem);
            Assert.That(ProofCheckOptionsRules.Readable(options), Is.SameAs(options), "options in range are read as they are");
        });
    }

    [Test]
    public void EveryOptionOutOfRangeIsNamedInTheDocumentsOrderTest()
    {
        var options = new ProofCheckOptionsData
        {
            MaxHeartbeats = -5,
            HardCapSeconds = 10_000,
            PermittedAxioms = ["a b"],
            Confirm = (ProofConfirm)3,
            ConfirmRate = 2,
            RecheckRate = double.PositiveInfinity
        };

        var readable = ProofCheckOptionsRules.Readable(options);

        Assert.Multiple(() =>
        {
            Assert.That(ProofCheckOptionsRules.Check(options).Select(problem => problem.Split('\'')[1]),
                Is.EqualTo(new[] { "max_heartbeats", "hard_cap_s", "permitted_axioms", "confirm", "confirm_rate", "recheck_rate" }));
            Assert.That((readable.MaxHeartbeats, readable.HardCapSeconds, readable.Confirm, readable.ConfirmRate, readable.RecheckRate), Is.EqualTo((0L, 0, ProofConfirm.All, 1d, 0.02d)));
            Assert.That(readable.PermittedAxioms, Is.EqualTo(ProofAxioms.STANDARD));
            Assert.That(options.MaxHeartbeats, Is.EqualTo(-5), "the options given stay as they were");
        });
    }

    #endregion

    #region Resolve Tests

    [Test]
    public void ResolvedOptionsStateTheNumbersTheRunUsesTest()
    {
        var resolved = ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData { PermittedAxioms = ["propext", "Quot.sound", "propext", "Classical.choice"] });

        Assert.Multiple(() =>
        {
            Assert.That((resolved.Profile, resolved.MaxHeartbeats, resolved.HardCapSeconds), Is.EqualTo(("lean-4.36.0-mathlib-fc4f59e5", 200_000L, 60)));
            Assert.That(resolved.PermittedAxioms, Is.EqualTo(new[] { "Classical.choice", "Quot.sound", "propext" }), "a policy is a set: sorted, each once");
        });
    }

    [Test]
    public void ResolveKeepsWhatWasSetTest()
    {
        var given = new ProofCheckOptionsData { Profile = "lean-4.37.0-mathlib-0123abcd", MaxHeartbeats = 400_000, HardCapSeconds = 30, PermittedAxioms = [], AllowNative = true, Confirm = ProofConfirm.Sample, ConfirmRate = 0.25, RecheckRate = 0 };
        var resolved = ProofCheckOptionsRules.Resolve(given);

        Assert.Multiple(() =>
        {
            Assert.That(resolved.Is(given), Is.True);
            Assert.That(resolved, Is.Not.SameAs(given));
        });
    }

    #endregion

    #region Tools

    private static TestCaseData Case(string name, Action<ProofCheckOptionsData> change, string problem)
    {
        return new TestCaseData(change, problem).SetName($"{{m}}({name})");
    }

    #endregion
}
