using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Tests.Options;

/// <summary>
/// The rules of a <c>replay</c>'s options: the ceilings of the contract, each rule's refusal and
/// the honest values it lets through, the copy a preflight reads with, and the options as a run
/// states them.
/// </summary>
[TestFixture]
public sealed class ProofReplayOptionsRulesTests
{
    #region Sources

    private static IEnumerable<TestCaseData> OutOfRange()
    {
        yield return Case("stages undefined", options => options.Stages = (ProofStages)3, "'stages' must be full, fast or both");
        yield return Case("permitted_axioms too many", options => options.PermittedAxioms = [.. Enumerable.Range(0, 65).Select(index => $"Axiom.n{index}")], "'permitted_axioms' must be a list of at most 64 Lean names");
        yield return Case("permitted_axioms no name", options => options.PermittedAxioms = ["propext;"], "'permitted_axioms' must be a list of at most 64 Lean names");
        yield return Case("permitted_axioms null", options => options.PermittedAxioms = null!, "'permitted_axioms' must be a list of at most 64 Lean names");
        yield return Case("memory_cap_mb above", options => options.MemoryCapMb = 24_577, "'memory_cap_mb' must be between 0 and 24576");
        yield return Case("memory_cap_mb below", options => options.MemoryCapMb = -1, "'memory_cap_mb' must be between 0 and 24576");
        yield return Case("wall_cap_min above", options => options.WallCapMinutes = 481, "'wall_cap_min' must be between 0 and 480");
        yield return Case("wall_cap_min below", options => options.WallCapMinutes = -1, "'wall_cap_min' must be between 0 and 480");
    }

    private static IEnumerable<TestCaseData> InRange()
    {
        yield return Case("both stages", options => options.Stages = ProofStages.Both, "");
        yield return Case("no axiom at all", options => options.PermittedAxioms = [], "");
        yield return Case("caps at their ceilings", options => (options.MemoryCapMb, options.WallCapMinutes) = (24_576, 480), "");
        yield return Case("caps least", options => (options.MemoryCapMb, options.WallCapMinutes) = (1, 1), "");
        yield return Case("native allowed", options => options.AllowNative = true, "");
    }

    #endregion

    #region Tests

    [Test]
    public void CeilingsAreTheNumbersOfTheContractTest()
    {
        Assert.That((ProofReplayOptionsRules.MAX_MEMORY_CAP_MB, ProofReplayOptionsRules.MAX_WALL_CAP_MINUTES), Is.EqualTo((24_576, 480)));
    }

    [Test]
    public void NewOptionsAreTheDefaultsTest()
    {
        var options = new ProofReplayOptionsData();

        Assert.Multiple(() =>
        {
            Assert.That((options.Stages, options.AllowNative, options.MemoryCapMb, options.WallCapMinutes), Is.EqualTo((ProofStages.Full, false, 0, 0)));
            Assert.That(options.PermittedAxioms, Is.EqualTo(ProofAxioms.STANDARD));
            Assert.That(ProofReplayOptionsRules.Check(options), Is.Empty);
        });
    }

    [TestCaseSource(nameof(OutOfRange))]
    public void AnOptionOutOfRangeIsNamedTest(Action<ProofReplayOptionsData> change, string problem)
    {
        var options = new ProofReplayOptionsData();
        change(options);

        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayOptionsRules.Check(options), Is.EqualTo(new[] { problem }));
            Assert.That(ProofReplayOptionsRules.Check(ProofReplayOptionsRules.Readable(options)), Is.Empty, "the readable copy is in range");
            Assert.That(() => ProofReplayOptionsRules.Resolve(options), Throws.Nothing, "a stranger's options never throw");
        });
    }

    [TestCaseSource(nameof(InRange))]
    public void AnOptionInRangePassesTest(Action<ProofReplayOptionsData> change, string problem)
    {
        var options = new ProofReplayOptionsData();
        change(options);

        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayOptionsRules.Check(options), Is.Empty, problem);
            Assert.That(ProofReplayOptionsRules.Readable(options), Is.SameAs(options));
        });
    }

    [Test]
    public void ResolvedOptionsHoldThePolicyAsASetAndTheCapsAsGivenTest()
    {
        var resolved = ProofReplayOptionsRules.Resolve(new ProofReplayOptionsData { Stages = ProofStages.Fast, PermittedAxioms = ["propext", "Classical.choice", "propext"], MemoryCapMb = 0, WallCapMinutes = 30 });

        Assert.Multiple(() =>
        {
            Assert.That(resolved.PermittedAxioms, Is.EqualTo(new[] { "Classical.choice", "propext" }));
            Assert.That((resolved.Stages, resolved.MemoryCapMb, resolved.WallCapMinutes), Is.EqualTo((ProofStages.Fast, 0, 30)), "a cap at 0 is computed per verification, never filled here");
        });
    }

    #endregion

    #region Tools

    private static TestCaseData Case(string name, Action<ProofReplayOptionsData> change, string problem)
    {
        return new TestCaseData(change, problem).SetName($"{{m}}({name})");
    }

    #endregion
}
