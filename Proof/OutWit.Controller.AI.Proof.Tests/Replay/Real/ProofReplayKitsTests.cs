using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Lean.Real;

namespace OutWit.Controller.AI.Proof.Tests.Replay.Real;

/// <summary>
/// The kits through both verifications of the full stage on a node of the build server, on Linux, Windows
/// and macOS: each completed formalization is accepted by the comparator and by nanoda, and what each copy
/// cost against its caps is recorded; every doctored copy is refused by <c>Proof.Compare</c> with its
/// outcome (a statement replaced by <c>True</c>, a definition changed, another wording, an axiom outside the
/// policy, <c>sorry</c>), or by the pre-check before any program (a theorem removed, the export cut short), and
/// nanoda's word on each is recorded. A kernel accepts the statement replaced by <c>True</c>: that is why
/// a kernel's acceptance never stands without the comparator's.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofReplayRealNode.CATEGORY)]
[Category(ProofReplayRealNode.KITS)]
[NonParallelizable]
public sealed class ProofReplayKitsTests
{
    #region Constants

    /// <summary>The kits: their names in the files' and in the pins'.</summary>
    public static readonly object[] KITS = [new object[] { "pfr", ProofReplayPins.PFR }, new object[] { "carleson", ProofReplayPins.CARLESON }];

    #endregion

    #region Fields

    private readonly List<string> m_written = [];
    private ProofReplayRealNode m_node = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        m_node = ProofReplayRealNode.Require();
        await m_node.SetupAsync();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var path in m_written)
            File.Delete(path);

        m_written.Clear();
    }

    #endregion

    #region Honest Tests

    [TestCaseSource(nameof(KITS))]
    public async Task TheKitIsAcceptedByBothVerificationsTest(string name, string kit)
    {
        var solution = m_node.Kit(name, "solution");
        var challenge = m_node.Kit(name, "challenge");

        var compare = await m_node.RunAsync($"kit={name} copy=honest", await m_node.PackageAsync(ProofResultWords.COMPARE, solution, challenge, kit));
        var kernel = await m_node.RunAsync($"kit={name} copy=honest", await m_node.PackageAsync(ProofResultWords.KERNEL, solution, challenge, kit));

        Assert.Multiple(() =>
        {
            foreach (var result in new[] { compare, kernel })
            {
                Assert.That(result.FaultCode, Is.Empty, result.FaultMessage);
                Assert.That((result.Execution, result.Outcome), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.ACCEPTED)), result.Ending?.Message);
                Assert.That(result.Precheck!.Verdict, Is.EqualTo(ProofExportCodes.ACCEPTED));
                Assert.That(result.ExportSha256, Is.EqualTo(m_node.Pins.Export(kit, "SOLUTION").Sha256));
                Assert.That(result.Seconds, Is.Positive);
                Assert.That(result.PeakBytes, Is.Positive.And.LessThanOrEqualTo(result.Caps!.MemoryBytes), "the tree's peak within its cap");
                if (ProofReplayRealNode.Sandbox.Length > 0)
                    Assert.That(result.Sandbox, Is.EqualTo(ProofReplayRealNode.Sandbox));
            }

            Assert.That(compare.ChallengeExportSha256, Is.EqualTo(m_node.Pins.Export(kit, "CHALLENGE").Sha256));
            Assert.That(compare.Precheck!.Is(kernel.Precheck!), Is.True, "both copies' pre-checks agree, member for member");
            Assert.That(m_node.Running(), Is.Empty, "nothing of the trees runs on");
        });
    }

    #endregion

    #region Doctored Tests

    [TestCaseSource(nameof(KITS))]
    public async Task AStatementReplacedByTrueIsRefusedByCompareAndAcceptedByAKernelWhichIsWhyAKernelNeverStandsAloneTest(string name, string kit)
    {
        var theorem = m_node.Pins.Theorems(kit)[0];
        var copy = Doctored(name, "true", path => ProofReplayDoctor.TrueStatement(m_node.Kit(name, "solution"), path, theorem));

        var (compare, kernel) = await BothAsync(name, "true", copy, kit);

        Assert.Multiple(() =>
        {
            Assert.That(compare.Outcome, Is.EqualTo(ProofResultWords.STATEMENT_MISMATCH), compare.Ending?.Message);
            Assert.That(compare.Ending!.Message, Does.StartWith("error: Challenge and solution theorem statement do not match: '" + theorem + "'"));
            Assert.That(kernel.Outcome, Is.EqualTo(ProofResultWords.ACCEPTED), "a kernel checks what is there: the statement True, proved");
        });
    }

    [TestCaseSource(nameof(KITS))]
    public async Task AChangedDefinitionIsRefusedByCompareTest(string name, string kit)
    {
        var definition = m_node.Pins.Of(kit, "DEFINITION");
        var copy = Doctored(name, "hints", path => ProofReplayDoctor.OtherHints(m_node.Kit(name, "solution"), path, definition));

        var (compare, _) = await BothAsync(name, "definition", copy, kit);

        Assert.Multiple(() =>
        {
            Assert.That(compare.Outcome, Is.EqualTo(ProofResultWords.STATEMENT_MISMATCH), compare.Ending?.Message);
            Assert.That(compare.Ending!.Message, Is.EqualTo($"error: Const does not match between challenge and target '{definition}'"));
        });
    }

    [Test]
    public async Task AnotherWordingIsRefusedByCompareTest()
    {
        const string NAME = "pfr";
        var compare = await m_node.RunAsync($"kit={NAME} copy=wording",
            await m_node.PackageAsync(ProofResultWords.COMPARE, m_node.Kit(NAME, "solution"), m_node.Kit(NAME, "wording"), ProofReplayPins.PFR));

        Assert.Multiple(() =>
        {
            Assert.That(compare.Outcome, Is.EqualTo(ProofResultWords.STATEMENT_MISMATCH), compare.Ending?.Message);
            Assert.That(compare.Ending!.Message, Does.StartWith("error: Challenge and solution theorem statement do not match: '"));
        });
    }

    [TestCaseSource(nameof(KITS))]
    public async Task AnAxiomOutsideThePolicyIsRefusedByCompareTest(string name, string kit)
    {
        var (compare, kernel) = await BothAsync(name, "policy", m_node.Kit(name, "solution"), kit, axioms: ["propext", "Quot.sound"]);

        Assert.Multiple(() =>
        {
            Assert.That(compare.Outcome, Is.EqualTo(ProofResultWords.AXIOMS_REFUSED), compare.Ending?.Message);
            Assert.That(compare.Ending!.Message, Is.EqualTo("error: Illegal axiom detected: 'Classical.choice'"));
            Assert.That(kernel.Execution, Is.EqualTo(ProofResultWords.COMPLETED), "nanoda's word on it is a word");
        });
    }

    [Test]
    public async Task ATheoremThatRestsOnSorryIsRefusedByCompareTest()
    {
        const string NAME = "carleson";
        var negative = m_node.Kit(NAME, "negative");
        string[] theorem = [m_node.Pins.Of(ProofReplayPins.CARLESON, "NEGATIVE_THEOREM")];
        var compare = await m_node.RunAsync($"kit={NAME} copy=sorry", await m_node.PackageAsync(ProofResultWords.COMPARE, negative, negative, ProofReplayPins.CARLESON, theorem));
        var kernel = await m_node.RunAsync($"kit={NAME} copy=sorry", await m_node.PackageAsync(ProofResultWords.KERNEL, negative, negative, ProofReplayPins.CARLESON, theorem));

        Assert.Multiple(() =>
        {
            Assert.That(compare.Outcome, Is.EqualTo(ProofResultWords.AXIOMS_REFUSED), compare.Ending?.Message);
            Assert.That(compare.Ending!.Message, Is.EqualTo("error: Illegal axiom detected: 'sorryAx'"));
            Assert.That(kernel.Execution, Is.EqualTo(ProofResultWords.COMPLETED), "nanoda's word on it is a word");
        });
    }

    [TestCaseSource(nameof(KITS))]
    public async Task ATheoremRemovedIsRefusedByThePrecheckBeforeAnyProgramTest(string name, string kit)
    {
        var copy = Doctored(name, "removed", path => ProofReplayDoctor.Without(m_node.Kit(name, "solution"), path, m_node.Pins.Theorems(kit)[0]));

        var (compare, kernel) = await BothAsync(name, "removed", copy, kit);

        AssertRefusedBeforeAnyProgram(compare, kernel);
    }

    [TestCaseSource(nameof(KITS))]
    public async Task AnExportCutShortIsRefusedByThePrecheckBeforeAnyProgramTest(string name, string kit)
    {
        var copy = Doctored(name, "cut", path => ProofReplayDoctor.CutBefore(m_node.Kit(name, "solution"), path, m_node.Pins.Theorems(kit)[0]));

        var (compare, kernel) = await BothAsync(name, "cut", copy, kit);

        AssertRefusedBeforeAnyProgram(compare, kernel);
    }

    #endregion

    #region Tools

    private async Task<(ProofVerificationResultData Compare, ProofVerificationResultData Kernel)> BothAsync(string name, string label, string solution, string kit,
        IReadOnlyList<string>? axioms = null)
    {
        var challenge = m_node.Kit(name, "challenge");
        var compare = await m_node.RunAsync($"kit={name} copy={label}", await m_node.PackageAsync(ProofResultWords.COMPARE, solution, challenge, kit, axioms: axioms));
        var kernel = await m_node.RunAsync($"kit={name} copy={label}", await m_node.PackageAsync(ProofResultWords.KERNEL, solution, challenge, kit, axioms: axioms));
        Assert.Multiple(() =>
        {
            Assert.That(compare.FaultCode, Is.Empty, compare.FaultMessage);
            Assert.That(kernel.FaultCode, Is.Empty, kernel.FaultMessage);
            Assert.That(m_node.Running(), Is.Empty, "nothing of the trees runs on");
        });
        return (compare, kernel);
    }

    /// <summary>A doctored copy, written into the tests' folder; removed when the test is over.</summary>
    private string Doctored(string name, string label, Action<string> write)
    {
        var path = Path.Combine(m_node.Work, $"{name}-{label}.ndjson");
        write(path);
        m_written.Add(path);
        return path;
    }

    private static void AssertRefusedBeforeAnyProgram(ProofVerificationResultData compare, ProofVerificationResultData kernel)
    {
        Assert.Multiple(() =>
        {
            foreach (var result in new[] { compare, kernel })
            {
                Assert.That(result.Precheck!.Verdict, Is.EqualTo(ProofExportCodes.THEOREM_MISSING));
                Assert.That((result.Execution, result.Outcome), Is.EqualTo((ProofResultWords.COMPLETED, ProofResultWords.UNDETERMINED)));
                Assert.That(result.Ending, Is.Null, "no program started");
                Assert.That(result.Seconds, Is.Null);
            }

            Assert.That(compare.Precheck!.Is(kernel.Precheck!), Is.True, "both copies' pre-checks agree");
        });
    }

    #endregion
}
