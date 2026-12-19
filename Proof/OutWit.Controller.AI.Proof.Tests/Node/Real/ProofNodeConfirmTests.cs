using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Profile;
using OutWit.Engine.Data.Benchmark;

namespace OutWit.Controller.AI.Proof.Tests.Node.Real;

/// <summary>
/// Confirmations on a node that has the toolchain and no library, on every platform: the comparator judges with
/// the controller's own program on its path, the toolchain's, and none of the machine's; it does not without
/// it; and the machine gets its rate of confirmations, and no rate of checks when it cannot hold the library.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofNodeReal.SMALL)]
[NonParallelizable]
public sealed class ProofNodeConfirmTests
{
    #region Constants

    private const string PATH = "PATH";

    #endregion

    #region Fields

    private ProofEngineRig m_engine = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        m_engine = ProofNodeReal.Require();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        m_engine?.Dispose();
    }

    #endregion

    #region Confirmation Tests

    [Test]
    public async Task TheComparatorJudgesWithNoProgramOfTheMachinesTest()
    {
        var node = ProofNodeReal.NodeOf(m_engine);
        using var profile = await node.PrepareAsync(ProofProfileUse.Confirm, null, m_engine.Log, CancellationToken.None);
        Assert.That(profile.Reason, Is.Empty);
        var setup = profile.Setup!;
        var folder = Path.Combine(m_engine.Root, "pair");
        var pair = node.Lean.Pair(setup, folder, CancellationToken.None);
        Assert.That(pair.Problem, Is.Empty);

        // The test's own path is empty too: a program of a system asks its parent's when its own has nothing.
        var path = Environment.GetEnvironmentVariable(PATH);
        Environment.SetEnvironmentVariable(PATH, "");
        try
        {
            var given = ProofLeanEnvironment.ForComparator(setup, folder)[PATH].Split(Path.PathSeparator);
            var programs = Directory.GetFiles(setup.Tools.Single()).Select(Path.GetFileName).ToList();
            TestContext.Out.WriteLine($"on the comparator's path: the toolchain's folder and one of ours, with {string.Join(", ", programs)}");

            var proved = Confirm(node, setup, pair.Request(Folder("proved")));
            var hole = pair.Request(Folder("hole"));
            var unproved = Confirm(node, setup, new ProofConfirmRequest
            {
                Folder = hole.Folder, Theorem = hole.Theorem, ChallengeKey = hole.ChallengeKey, Solution = hole.Challenge, Challenge = hole.Challenge,
                ChallengeExportKey = hole.ChallengeExportKey, Lean = hole.Lean, MemoryCap = hole.MemoryCap
            });
            var alone = Confirm(node, new ProofLeanSetup { Root = setup.Root }, pair.Request(Folder("alone")));

            Assert.Multiple(() =>
            {
                Assert.That(given, Is.EqualTo(new[] { setup.Bin, setup.Tools.Single() }));
                Assert.That(Path.GetFullPath(setup.Tools.Single()), Does.StartWith(Path.GetFullPath(node.Store.Folder)), "ours lies in the store");
                Assert.That(programs.Select(Path.GetFileNameWithoutExtension), Does.Contain("which").And.Not.Contain("git").And.Not.Contain("env"));
                Assert.That(proved.Result, Is.EqualTo(ProofRunWords.CONFIRMED), proved.Message);
                Assert.That(unproved.Outcome, Is.EqualTo(ProofResultWords.AXIOMS_REFUSED), unproved.Message);
                Assert.That(alone.Execution, Is.EqualTo(ProofResultWords.UNSUPPORTED), "without it the comparator does not judge: it is what answers it");
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable(PATH, path);
        }
    }

    #endregion

    #region Benchmark Tests

    [Test]
    public async Task TheMachineGetsItsRateOfConfirmationsTest()
    {
        var result = await m_engine.Node.RunBenchmark("Proof.ConfirmBatch");
        TestContext.Out.WriteLine(ProofBenchmark.Describe((WitBenchmarkResult)result));
        foreach (var line in m_engine.Log.Lines.Select(line => line.Text).Where(line => line.StartsWith("Proof: ", StringComparison.Ordinal)))
            TestContext.Out.WriteLine("    " + line);

        Assert.Multiple(() =>
        {
            Assert.That(result.Iterations, Is.Positive, m_engine.Log.Text);
            Assert.That(result.Rate, Is.Positive);
            Assert.That(m_engine.Temp.Left, Is.Empty);
        });
        m_engine.AssertNoLeak([]);
    }

    [Test]
    public async Task AMachineThatCannotHoldTheLibrarySaysSoAndFetchesNothingTest()
    {
        var asked = ProofDegreeAdmission.Shared.Ask();
        TestContext.Out.WriteLine($"this machine: {asked.Degree}; {asked.Reason}");
        if (asked.Degree > 0)
            Assert.Pass("This build runner holds the library: what it does with a package is the golden tests' to show.");

        var before = Parts();
        var check = await m_engine.Node.RunBenchmark("Proof.CheckBatch");
        var package = await ProofNodeRig.PackageAsync(m_engine.Blobs, m_engine.Root, ProofPackageKind.Items, ProofResultWords.CHECK, ProofNodeRig.Items(2), item => item.Index);
        var answer = (await m_engine.CheckAsync(package)).Single();

        Assert.Multiple(() =>
        {
            Assert.That(check.Iterations, Is.Zero);
            Assert.That(answer.FaultCode, Is.EqualTo(ProofResultWords.MEMORY_INSUFFICIENT));
            Assert.That(Parts(), Is.EqualTo(before), "the library was not fetched");
        });
    }

    #endregion

    #region Tools

    private static ProofConfirmResult Confirm(ProofNode node, ProofLeanSetup setup, ProofConfirmRequest request)
    {
        var result = node.Lean.Confirm(setup, request, CancellationToken.None);
        TestContext.Out.WriteLine($"{Path.GetFileName(request.Folder)}: {result.Outcome}, {result.Execution}, {result.Seconds:F1} s, {result.PeakMemory >> 20} MiB: {result.Message}");
        return result;
    }

    private string Folder(string name)
    {
        return Directory.CreateDirectory(Path.Combine(m_engine.Root, "confirm-" + name)).FullName;
    }

    private List<string?> Parts()
    {
        return [.. Directory.GetDirectories(Path.Combine(ProofNodeReal.NodeOf(m_engine).Store.Folder, "parts")).Select(Path.GetFileName).Order()];
    }

    #endregion
}
