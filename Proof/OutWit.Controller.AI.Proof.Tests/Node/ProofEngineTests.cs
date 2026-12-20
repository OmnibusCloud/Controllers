using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.Grid.Model;
using OutWit.Engine.Data.Capabilities;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// The controller's activities through the engine to in-process nodes, as a run sends them, the toolchain's
/// programs stood in for: references go out, blobs are fetched, rows come back as blobs; what a node does not
/// take comes back with its code and the work goes on; a cancel ends what runs; what a script may say; and
/// the benchmarks a client runs. Nothing that comes back, and no line of the log, names the machine.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofEngineTests
{
    #region Constants

    private const string CHECK = "Proof.CheckBatch";
    private const string EXPORT = "Proof.ChallengeExport";
    private const string CONFIRM = "Proof.ConfirmBatch";
    private const string PREPARE = "Proof.PrepareProfile";
    private const string DIAGNOSTICS = "Proof.RuntimeDiagnostics";
    private const string MAKE = "Proof.MakeProfile";

    /// <summary>The activities of a node.</summary>
    private static readonly string[] NODE =
        [CHECK, EXPORT, CONFIRM, PREPARE, DIAGNOSTICS, MAKE, "Proof.Compare", "Proof.Kernel", "Proof.ExportCompiled", "Proof.ReplayModules", "Proof.Verify"];

    /// <summary>The activities of the host, which no node is given.</summary>
    private static readonly string[] HOST =
        ["Proof.Begin", "Proof.Capabilities", "Proof.Certify", "Proof.Collect", "Proof.Forget", "Proof.Plan", "Proof.PlanPreparations", "Proof.PlanReplay", "Proof.Preflight", "Proof.Settle",
            "Proof.SettleReplay", "Proof.Split", "Proof.Take"];

    /// <summary>A cancelled job ends within this.</summary>
    private static readonly TimeSpan SOON = TimeSpan.FromSeconds(10);

    #endregion

    #region Fields

    private ProofNodeRig m_node = null!;
    private ProofEngineRig m_engine = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        Start(new ProofNodeRig());
    }

    [TearDown]
    public void TearDown()
    {
        m_engine?.Dispose();
        m_node?.Dispose();
    }

    #endregion

    #region Offer Tests

    [TestCase(3_900, false, false)]
    [TestCase(5_120, false, true)]
    [TestCase(15_900, true, true)]
    public void AMachineIsOfferedWhatItsMemoryHoldsTest(long totalRamMb, bool checks, bool confirms)
    {
        var machine = new WitCapabilities { Memory = new WitCapabilitiesMemory { TotalRamMb = totalRamMb } };

        Assert.Multiple(() =>
        {
            Assert.That(m_engine.Node.IsCompatibleWith<WitActivityProofCheckBatch>(machine), Is.EqualTo(checks));
            Assert.That(m_engine.Node.IsCompatibleWith<WitActivityProofChallengeExport>(machine), Is.EqualTo(checks));
            Assert.That(m_engine.Node.IsCompatibleWith<WitActivityProofConfirmBatch>(machine), Is.EqualTo(confirms));
            Assert.That(m_engine.Node.IsCompatibleWith<WitActivityProofPrepareProfile>(machine), Is.EqualTo(confirms));
            Assert.That(m_engine.Node.IsCompatibleWith<WitActivityProofRuntimeDiagnostics>(machine), Is.True);
        });
    }

    #endregion

    #region Package Tests

    [Test]
    public void TheActivitiesAreTheNodesAndTheHostsTest()
    {
        Assert.That(m_engine.Node.RegisteredActivities.Where(name => name.StartsWith("Proof.", StringComparison.Ordinal)), Is.EquivalentTo(NODE.Concat(HOST)));
    }

    [Test]
    public async Task PackagesGoFromItemsToConfirmationsTest()
    {
        m_node.Lean.Judge = index => index == 3 ? ProofNodeLeanFake.Result(Proof.Check.ProofCheckVerdict.Rejected, error: "no") : null;
        var sets = new[] { ProofNodeRig.Items(5), ProofNodeRig.Items(4), ProofNodeRig.Items(1) };
        var packages = await Task.WhenAll(sets.Select(items => ItemsAsync(items)));

        var answers = await m_engine.CheckAsync(packages);
        var checkedRows = Of(packages[0], answers, ProofPackageKind.Rows, out List<ProofCheckRowData> rows);

        var challenges = ProofNodeChain.Challenges(sets[0]);
        var challengePackage = await PackageAsync(ProofPackageKind.Challenges, ProofResultWords.CHALLENGE_EXPORT, challenges, entry => entry.Index);
        Of(challengePackage, await m_engine.ExportAsync(challengePackage), ProofPackageKind.ChallengeRows, out List<ProofChallengeRowData> exported);

        var confirmations = ProofNodeChain.Confirmations(sets[0], rows, exported);
        var confirmPackage = await PackageAsync(ProofPackageKind.Confirmations, ProofResultWords.CONFIRM, confirmations, entry => entry.Index);
        Of(confirmPackage, await m_engine.ConfirmAsync(confirmPackage), ProofPackageKind.ConfirmationRows, out List<ProofConfirmRowData> confirmed);

        Assert.Multiple(() =>
        {
            Assert.That(answers, Has.Count.EqualTo(3));
            Assert.That(answers.Select(answer => answer.ResultCount).Order(), Is.EqualTo(new[] { 1, 4, 5 }));
            Assert.That(rows.Select(row => row.Row.Verdict), Is.EqualTo(new[]
            {
                ProofResultWords.ACCEPTED, ProofResultWords.ACCEPTED, ProofResultWords.ACCEPTED, ProofResultWords.REJECTED, ProofResultWords.ACCEPTED
            }));
            Assert.That(checkedRows.Degree, Is.EqualTo(4));
            Assert.That(confirmations, Has.Count.EqualTo(4));
            Assert.That(confirmed.Select(row => row.Result), Has.All.EqualTo(ProofRunWords.CONFIRMED));
            Assert.That(m_engine.Nodes.Shares, Is.GreaterThanOrEqualTo(3));
            Assert.That(m_engine.Temp.Left, Is.Empty, "every package's folder is gone");
            Assert.That(m_node.Server.Requests.Count(request => request.Contains("toolchain", StringComparison.Ordinal)), Is.EqualTo(1), "one preparation serves every activity of the process");
        });

        m_engine.AssertNoLeak([.. answers.Select(Text), .. rows.Select(row => row.Row.ToString() + row.Row.Error?.Message), .. exported.Select(row => row + row.Message), .. confirmed.Select(row => row + row.Message)]);
    }

    [Test]
    public async Task APackageHandedToANodeComesBackTest()
    {
        var package = await ItemsAsync(ProofNodeRig.Items(3));
        var answer = await m_engine.HandAsync(CHECK, package);

        Assert.That(ProofNodeRig.Rows<ProofCheckRowData>(m_engine.Blobs, answer, ProofPackageKind.Rows).Select(row => row.Row.Verdict), Is.EqualTo(Enumerable.Repeat(ProofResultWords.ACCEPTED, 3)));
        Assert.That(answer.Ticket, Is.EqualTo(package.Ticket));
    }

    [Test]
    public async Task APackageANodeDoesNotTakeComesBackWithItsCodeTest()
    {
        var good = await ItemsAsync(ProofNodeRig.Items(2));
        var hashed = await ItemsAsync(ProofNodeRig.Items(2));
        hashed.EntriesSha256 = new string('0', 64);
        var damaged = await ItemsAsync(ProofNodeRig.Items(2));
        m_engine.Blobs.Overwrite(damaged.EntriesBlobId, new byte[damaged.EntriesBytes]);
        var version = await ItemsAsync(ProofNodeRig.Items(2));
        version.RequiredControllerVersion = "0.0.1";
        var profile = await ItemsAsync(ProofNodeRig.Items(2));
        profile.ProfileManifestSha256 = new string('0', 64);
        var gone = await ItemsAsync(ProofNodeRig.Items(2));
        gone.EntriesBlobId = Guid.NewGuid();

        var answers = await m_engine.CheckAsync(good, hashed, damaged, version, profile, gone);

        string CodeOf(ProofBatchData package) => answers.Single(answer => answer.Ticket == package.Ticket).FaultCode;
        Assert.Multiple(() =>
        {
            Assert.That(CodeOf(good), Is.Empty);
            Assert.That(CodeOf(hashed), Is.EqualTo(ProofResultWords.PACKAGE_HASH_MISMATCH));
            Assert.That(CodeOf(damaged), Is.EqualTo(ProofResultWords.PACKAGE_HASH_MISMATCH));
            Assert.That(CodeOf(version), Is.EqualTo(ProofResultWords.VERSION_MISMATCH));
            Assert.That(CodeOf(profile), Is.EqualTo(ProofResultWords.PROFILE_UNAVAILABLE));
            Assert.That(CodeOf(gone), Is.EqualTo(ProofResultWords.DOWNLOAD_FAILED));
            Assert.That(answers.Where(answer => answer.FaultCode.Length > 0).Select(answer => answer.ResultsBlobId), Has.All.EqualTo(Guid.Empty));
            Assert.That(answers.Where(answer => answer.FaultCode.Length > 0).Select(answer => answer.FaultMessage), Has.All.Not.Empty);
            Assert.That(m_engine.Temp.Left, Is.Empty);
        });
        m_engine.AssertNoLeak(answers.Select(Text));
    }

    [Test]
    public async Task ANodeWhoseDegreeIsNoughtSaysSoFetchesNothingAndConfirmsTest()
    {
        Start(new ProofNodeRig(ProofDegreeFake.Linux(cores: 4, total: 5, available: 4)));

        var refused = (await m_engine.CheckAsync(await ItemsAsync(ProofNodeRig.Items(2)))).Single();
        var requests = m_node.Server.Requests.Count;
        var diagnostics = await m_engine.DiagnosticsAsync();
        var prepared = await m_engine.PrepareAsync(ProofProfilePins.ID);

        Assert.Multiple(() =>
        {
            Assert.That(refused.FaultCode, Is.EqualTo(ProofResultWords.MEMORY_INSUFFICIENT));
            Assert.That(requests, Is.Zero, "nothing was fetched for a package that cannot be worked on");
            Assert.That(diagnostics.CheckDegree, Is.Zero);
            Assert.That(diagnostics.DegreeReason, Is.Not.Empty);
            Assert.That(prepared.Prepared, Is.EqualTo(ProofPreparationData.TOOLCHAIN));
            Assert.That(prepared.CheckDegree, Is.Zero);
            Assert.That(m_node.Server.Requests, Has.All.Contains("toolchain"), "the library is not fetched by a machine that cannot use it");
        });
        m_engine.AssertNoLeak([Text(refused), diagnostics.ToString() + diagnostics.DegreeReason, prepared.ToString() + prepared.DegreeReason]);
    }

    [Test]
    public async Task ACancelInTheMiddleEndsEverythingTest()
    {
        m_node.Lean.Hold = true;
        var job = m_engine.StartAsync(await ItemsAsync(ProofNodeRig.Items(12)), await ItemsAsync(ProofNodeRig.Items(12)));
        Assert.That(await m_node.Lean.Started.WaitAsync(SOON), Is.True);

        var done = await m_engine.CancelAsync(SOON);
        var ended = await Task.WhenAny(job, Task.Delay(SOON));

        Assert.Multiple(() =>
        {
            Assert.That(done, Is.True, "both packages ended soon after the cancel");
            Assert.That(ended, Is.SameAs(job), "and the job with them");
            Assert.That(m_node.Lean.Running, Is.Zero, "no program of it runs");
            Assert.That(m_engine.Temp.Left, Is.Empty, "and nothing of it lies on the disk");
        });
        Assert.That(m_engine.Nodes.Ended, Has.All.EqualTo(WitProcessingResult.Cancelled), "the host is told that it was cancelled, and given nothing");
        Assert.That(m_engine.Nodes.Given, Has.Count.LessThanOrEqualTo(2), "what one node did not do went to no other");
        Assert.That((await job).Result, Is.EqualTo(WitProcessingResult.Cancelled));
        m_engine.AssertNoLeak([(await job).Message]);
    }

    [Test]
    public async Task AFailureOfTheNodesOwnIsSaidInFixedWordsTest()
    {
        m_node.Lean.Judge = _ => throw new InvalidOperationException($"Could not open '{Path.Combine(m_node.Root, "some", "item.lean")}'.");

        var answers = await m_engine.CheckAsync(await ItemsAsync(ProofNodeRig.Items(1)));

        // The activity completes with a fault: a failed task would cost the node everything it was given with it.
        Assert.Multiple(() =>
        {
            Assert.That(answers.Select(answer => (answer.FaultCode, answer.FaultMessage, answer.ResultCount)), Is.All.EqualTo((ProofResultWords.TOOLCHAIN_UNAVAILABLE, ProofNodeFaults.OWN, 0)));
            Assert.That(answers, Has.Count.EqualTo(1));
            Assert.That(m_engine.Log.Text, Does.Contain("item.lean"), "the node's log says what happened");
            Assert.That(m_engine.Temp.Left, Is.Empty);
        });
        m_engine.AssertNoLeak(answers.Select(answer => answer.FaultMessage));
    }

    #endregion

    #region Preparation Tests

    [Test]
    public async Task AProfileIsMadeReadyOnceAndTheDiagnosticsSayItTest()
    {
        var before = await m_engine.DiagnosticsAsync();
        var first = await m_engine.PrepareAsync(ProofProfilePins.ID);
        var second = await m_engine.PrepareAsync(ProofProfilePins.ID);
        var other = await m_engine.PrepareAsync("another");
        var after = await m_engine.DiagnosticsAsync();

        Assert.Multiple(() =>
        {
            Assert.That(before.ProfilesHeld, Is.Empty);
            Assert.That(first.Prepared, Is.EqualTo(ProofPreparationData.PROFILE));
            Assert.That(first.FetchedBytes, Is.Positive);
            Assert.That(first.Steps, Is.Not.Empty);
            Assert.That(second.Prepared, Is.EqualTo(ProofPreparationData.PROFILE));
            Assert.That(second.FetchedBytes, Is.Zero);
            Assert.That(second.Steps, Is.Empty);
            Assert.That(other.FaultCode, Is.EqualTo(ProofResultWords.PROFILE_UNAVAILABLE));
            Assert.That(after.ProfilesHeld, Is.Not.Empty);
            Assert.That(after.Sandbox, Is.AnyOf(ProofResultWords.BWRAP, ProofResultWords.NONE));
            Assert.That(after.Sandbox == ProofResultWords.BWRAP || after.SandboxProblem.Length > 0, "a node without the sandbox says why");
            Assert.That(after.ControllerVersion, Is.EqualTo(ControllerBuildInfo.VERSION));
        });
        m_engine.AssertNoLeak([before.ToString(), first.ToString(), second.ToString(), other + other.FaultMessage, after + string.Join(' ', after.ProfilesHeld) + after.SandboxProblem]);
    }

    #endregion

    #region Script Tests

    [TestCase("ProofResultBatch:result = Proof.CheckBatch();")]
    [TestCase("ProofResultBatch:result = Proof.CheckBatch(package, package);")]
    [TestCase("ProofResultBatch:result = Proof.CheckBatch(\"package\");")]
    [TestCase("ProofResultBatch:result = Proof.ChallengeExport();")]
    [TestCase("ProofResultBatch:result = Proof.ConfirmBatch(1);")]
    [TestCase("ProofPreparation:result = Proof.PrepareProfile();")]
    [TestCase("ProofRuntimeDiagnostics:result = Proof.RuntimeDiagnostics(package);")]
    public void ACallWithOtherParametersDoesNotCompileTest(string call)
    {
        Assert.That(() => m_engine.Engine.Compile($"Job:Wrong(ProofBatch:package) {{ {call} }}"), Throws.Exception);
        Assert.That(() => m_engine.Engine.Compile("Job:Right(ProofBatch:package) { ProofResultBatch:result = Proof.CheckBatch(package); }"), Throws.Nothing);
    }

    #endregion

    #region Benchmark Tests

    [Test]
    public async Task EveryActivityHasAResultOfItsBenchmarkTest()
    {
        m_node.Lean.Judge = index => ProofNodeLeanFake.Result(ProofBenchmarkItems.ALL[index].Verdict);
        m_node.Lean.Challenged = _ => null;

        var results = new Dictionary<string, IWitBenchmarkResult>();
        foreach (var activity in m_engine.Node.RegisteredActivities.Where(name => name.StartsWith("Proof.", StringComparison.Ordinal)))
            results[activity] = await m_engine.Node.RunBenchmark(activity);

        Assert.Multiple(() =>
        {
            foreach (var activity in new[] { CHECK, EXPORT, CONFIRM })
            {
                Assert.That(results[activity].Iterations, Is.Positive, activity);
                Assert.That(results[activity].Rate, Is.Positive, activity);
                Assert.That(results[activity].Unit, Is.EqualTo(ProofBenchmark.UNIT), activity);
            }

            Assert.That(m_node.Lean.Checks, Has.Count.EqualTo(ProofBenchmarkItems.ALL.Count), "what runs the profile on a project's compiled files has the checks' measurement");
            Assert.That(m_node.Lean.Challenges, Has.Count.EqualTo(ProofBenchmarkItems.ALL.Count), "the challenges' exports have their own");
            Assert.That(m_node.Lean.Pairs, Is.EqualTo(1), "and a replay's verifications have the confirmations'");
            Assert.That((results[MAKE].Iterations, results[MAKE].Rate), Is.EqualTo((results[CONFIRM].Iterations, results[CONFIRM].Rate)), "as the making of a replay profile has");
            Assert.That(results[PREPARE].Iterations + results[DIAGNOSTICS].Iterations, Is.Zero, "nothing to measure: the engine's own result");
            Assert.That(m_engine.Temp.Left, Is.Empty);
        });
        m_engine.AssertNoLeak(results.Values.SelectMany(result => result.Custom?.Select(pair => pair.Key + pair.Value) ?? []));
    }

    [Test]
    public async Task AMachineThatCannotHoldTheProfileStillHasAResultOfEveryBenchmarkTest()
    {
        Start(new ProofNodeRig(ProofDegreeFake.Linux(cores: 4, total: 5, available: 4)));

        var check = await m_engine.Node.RunBenchmark(CHECK);
        var export = await m_engine.Node.RunBenchmark(EXPORT);
        var requests = m_node.Server.Requests.Count;
        var confirm = await m_engine.Node.RunBenchmark(CONFIRM);

        Assert.Multiple(() =>
        {
            Assert.That(check.Iterations + export.Iterations, Is.Zero, "not measured, and said so");
            Assert.That(check.Custom?[ProofBenchmark.REASON], Is.Not.Empty);
            Assert.That(requests, Is.Zero, "the degree is asked before anything is fetched");
            Assert.That(confirm.Iterations, Is.Positive);
            Assert.That(m_node.Server.Requests, Has.All.Contains("toolchain"));
        });
    }

    [TestCase("git", ProofNodeFaults.NO_GIT)]
    [TestCase("curl", ProofNodeFaults.NO_CURL)]
    [TestCase("disk", ProofNodeFaults.DISK)]
    public async Task AMachineThatCannotMakeAReplayProfileIsRankedBehindThoseThatCanTest(string lacking, string reason)
    {
        var able = await m_engine.Node.RunBenchmark(MAKE);
        Start(new ProofNodeRig());
        if (lacking == "disk")
            m_node.Free = ProofProfileMathlib.DISK;
        else
            m_node.Programs = () => new ProofProfilePrograms { Git = lacking == "git" ? null : "git", Curl = lacking == "curl" ? null : "curl" };

        var lacks = await m_engine.Node.RunBenchmark(MAKE);

        // By Grid's own order, in which the machine that cannot comes first when neither says what it can.
        var nodes = new[] { new ProofTestActivityNode(lacks), new ProofTestActivityNode(able) };
        Assert.Multiple(() =>
        {
            Assert.That(able.Iterations, Is.Positive);
            Assert.That(lacks.Iterations, Is.Zero);
            Assert.That(lacks.Custom?[ProofBenchmark.REASON], Is.EqualTo(reason));
            Assert.That(m_node.Server.Requests, Is.Empty, "nothing is fetched to find out");
            Assert.That(WitGridTaskAllocator.Rank(nodes).Select(ranked => ranked.Node), Is.EqualTo(new[] { nodes[1], nodes[0] }));
            Assert.That(m_engine.Temp.Left, Is.Empty);
        });
    }

    #endregion

    #region Tools

    /// <summary>The engine over a node whose machine, profile and programs are the rig's.</summary>
    private void Start(ProofNodeRig node)
    {
        m_engine?.Dispose();
        m_node?.Dispose();
        m_node = node;
        ProofNode.Give(node.Settings);
        m_engine = new ProofEngineRig(node.Root);
    }

    private Task<ProofBatchData> ItemsAsync(IReadOnlyCollection<ProofItemData> items)
    {
        return PackageAsync(ProofPackageKind.Items, ProofResultWords.CHECK, items, item => item.Index);
    }

    private Task<ProofBatchData> PackageAsync<T>(ProofPackageKind kind, string verification, IReadOnlyCollection<T> entries, Func<T, int> index) where T : class
    {
        return ProofNodeRig.PackageAsync(m_engine.Blobs, m_node.Root, kind, verification, entries, index);
    }

    private ProofResultBatchData Of<T>(ProofBatchData package, List<ProofResultBatchData> answers, ProofPackageKind kind, out List<T> rows) where T : class
    {
        var answer = answers.Single(candidate => candidate.Ticket == package.Ticket);
        rows = ProofNodeRig.Rows<T>(m_engine.Blobs, answer, kind);
        return answer;
    }

    private static string Text(ProofResultBatchData answer)
    {
        return answer + answer.FaultMessage;
    }

    #endregion
}
