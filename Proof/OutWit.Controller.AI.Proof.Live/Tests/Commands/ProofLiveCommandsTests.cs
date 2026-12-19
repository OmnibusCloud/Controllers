using OutWit.Controller.AI.Proof.Live.Commands;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Live.Server;
using OutWit.Controller.AI.Proof.Live.Tests.Mock;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Live.Tests.Commands;

[TestFixture]
public sealed class ProofLiveCommandsTests
{
    #region Constants

    private const string MACHINE = "LAB-BOX-07";

    #endregion

    #region Fields

    private string m_folder = null!;
    private ProofLiveServerFake m_server = null!;
    private int m_connects;

    #endregion

    #region Setup

    [SetUp]
    public void Setup()
    {
        m_folder = ProofLiveFixtures.Folder();
        m_server = new ProofLiveServerFake();
        m_connects = 0;
        foreach (var document in new[] { "results.jsonl", "report.json", "integrity.json", "provenance.json" })
            m_server.WithDocument(ProofLiveRun.RUN_SCRIPT, Path.GetFileNameWithoutExtension(document), Path.Combine(ProofLiveFixtures.CHECK, document));

        foreach (var document in new[] { "certificate.json", "report.json", "integrity.json", "provenance.json" })
            m_server.WithDocument(ProofLiveRun.REPLAY_SCRIPT, Path.GetFileNameWithoutExtension(document), Path.Combine(ProofLiveFixtures.REPLAY, document));
    }

    [TearDown]
    public void TearDown()
    {
        ProofLiveFixtures.Remove(m_folder);
    }

    #endregion

    #region Run Tests

    [Test]
    public async Task ARunUploadsTheSetSubmitsAndHoldsTheFourDocumentsTest()
    {
        var folder = Path.Combine(m_folder, "run");
        var (code, output) = await RunAsync($"run {Items()} --max-heartbeats 400000 --out {folder}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.OK), output);
        Assert.That(m_server.Uploaded, Is.EqualTo(new[] { "items.jsonl" }));
        var job = m_server.Jobs.Single();
        Assert.Multiple(() =>
        {
            Assert.That(job.Script, Is.EqualTo(ProofLiveRun.RUN_SCRIPT));
            Assert.That(job.Parameters[0], Is.TypeOf<Guid>());
            Assert.That(((ProofCheckOptionsData)job.Parameters[1]!).MaxHeartbeats, Is.EqualTo(400_000L));
            Assert.That(Directory.GetFiles(folder).Select(Path.GetFileName), Is.EquivalentTo(new[] { "results.jsonl", "report.json", "integrity.json", "provenance.json" }));
            Assert.That(output, Does.Contain("ProofRun submitted: job").And.Contain("verdicts  : accepted 3").And.Contain("result   : OK"));
        });
    }

    [Test]
    public async Task OptionsOutOfRangeAreRefusedBeforeAnythingIsSentTest()
    {
        var (code, output) = await RunAsync($"run {Items()} --hard-cap 100000 --out {Path.Combine(m_folder, "run")}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.USAGE));
        Assert.That(output, Does.Contain("'hard_cap_s' must be between"));
        Assert.That(m_server.Uploaded, Is.Empty);
        Assert.That(m_server.Jobs, Is.Empty);
    }

    [Test]
    public async Task ARunWithoutTheEnvironmentConnectsNowhereTest()
    {
        var (code, output) = await RunAsync($"run {Items()} --out {Path.Combine(m_folder, "run")}", environment: false);

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.USAGE));
        Assert.That(output, Does.Contain(ProofLiveEnvironment.SERVER_VARIABLE));
        Assert.That(m_connects, Is.Zero);
        Assert.That(Directory.Exists(Path.Combine(m_folder, "run")), Is.False, "no empty folder is left behind");
    }

    [Test]
    public async Task AJobThatFailedEndsTheRunWithTheServersWordsTest()
    {
        m_server.End = new ProofLiveJobEnd(false, "Failed", "a submission it refuses ends the job", TimeSpan.FromSeconds(2));
        var folder = Path.Combine(m_folder, "replay");

        var (code, output) = await RunAsync($"replay {Items()} {Items()} {Items()} --out {folder}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.FAILED));
        Assert.That(output, Does.Contain("Failed after").And.Contain("a submission it refuses ends the job"));
        Assert.That(Directory.Exists(folder), Is.False);
    }

    [Test]
    public async Task ADocumentThatDidNotComeFailsTheRunTest()
    {
        m_server.With(ProofLiveRun.RUN_SCRIPT, "integrity", null);

        var (code, output) = await RunAsync($"run {Items()} --out {Path.Combine(m_folder, "run")}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.FAILED));
        Assert.That(output, Does.Contain("integrity.json   DID NOT COME"));
    }

    #endregion

    #region Replay Tests

    [Test]
    public async Task AReplayUploadsItsThreeFilesInOrderAndPrintsTheCertificateTest()
    {
        var (code, output) = await RunAsync($"replay {Items()} {Example("certificate-pfr.json")} {Example("profile.json")} --stages full --out {Path.Combine(m_folder, "replay")}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.OK), output);
        Assert.That(m_server.Uploaded, Is.EqualTo(new[] { "items.jsonl", "certificate-pfr.json", "profile.json" }));
        Assert.That(m_server.Jobs.Single().Parameters, Has.Count.EqualTo(4));
        Assert.That(output, Does.Contain("kernels   : two_kernels").And.Contain("result   : OK"));
    }

    [Test]
    public async Task AReplayWhoseCertificateNamesAMachineIsAlarmingAndTheNameIsNeverPrintedTest()
    {
        var leaking = Path.Combine(m_folder, "certificate.json");
        File.Copy(Path.Combine(ProofLiveFixtures.REPLAY, "certificate.json"), leaking);
        ProofLiveFixtures.Replace(leaking, "\"name\":\"probe\"", $"\"name\":\"probe on {MACHINE}\"");
        m_server.WithDocument(ProofLiveRun.REPLAY_SCRIPT, "certificate", leaking);

        var (code, output) = await RunAsync($"replay {Items()} {Items()} {Items()} --out {Path.Combine(m_folder, "replay")}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.ALARM));
        Assert.That(output, Does.Contain(ProofLiveGuard.LOUD + "LEAK: certificate.json $.dimensions.source_provenance.project.name"));
        Assert.That(output, Does.Not.Contain(MACHINE));
    }

    #endregion

    #region Fetch Tests

    [Test]
    public async Task AFetchOfAJobOfAnotherScriptIsRefusedTest()
    {
        var job = await m_server.SubmitAsync(ProofLiveDiagnostics.SCRIPT, [], CancellationToken.None);

        var (code, output) = await RunAsync($"fetch {job.Id} --out {Path.Combine(m_folder, "fetch")}");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.USAGE));
        Assert.That(output, Does.Contain("not ProofRun or ProofReplay"));
    }

    #endregion

    #region Prepare Tests

    [Test]
    public async Task APreparationPrintsALineAnAnswerAndNoMachineTest()
    {
        m_server.With(ProofLivePrepare.SCRIPT, "result", new List<ProofPreparationData?>
        {
            new() { ProfileId = "p", Prepared = ProofPreparationData.PROFILE, FetchedBytes = 500L << 20, Seconds = 812.5, CheckDegree = 4, DegreeReason = "memory" },
            new() { ProfileId = "p", Prepared = ProofPreparationData.TOOLCHAIN, CheckDegree = 0, DegreeReason = "no_memory" },
            new() { ProfileId = "p", Prepared = "none", FaultCode = "disk_insufficient", FaultMessage = "The volume has not the free disk." }
        });

        var (code, output) = await RunAsync("prepare");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.FAILED));
        Assert.Multiple(() =>
        {
            Assert.That(m_server.Jobs.Single().Parameters, Is.EqualTo(new object?[] { "" }));
            Assert.That(output, Does.Contain("answer   1 of 3: profile p, fetched 500.0 MiB in 812.5 s; degree 4 (memory)"));
            Assert.That(output, Does.Contain("answer   2 of 3: toolchain p"));
            Assert.That(output, Does.Contain(ProofLiveGuard.LOUD + "answer   3 of 3: none p").And.Contain("fault disk_insufficient"));
            Assert.That(output, Does.Contain("answers  : 3: profile 1, toolchain 1, none 1; faults disk_insufficient 1"));
        });
    }

    [Test]
    public async Task APreparationHeldAsAnArrayIsReadAsWellTest()
    {
        m_server.With(ProofLivePrepare.SCRIPT, "result", new ProofPreparationData?[]
        {
            new() { ProfileId = "p", Prepared = ProofPreparationData.PROFILE, CheckDegree = 4, DegreeReason = "cores" },
            null
        });

        var (code, output) = await RunAsync("prepare --profile p");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.FAILED), "a machine that gave no answer");
        Assert.That(m_server.Jobs.Single().Parameters, Is.EqualTo(new object?[] { "p" }));
        Assert.That(output, Does.Contain("answer   1 of 2: profile p").And.Contain(ProofLiveGuard.LOUD + "answer   2 of 2: none").And.Contain("answers  : 2: profile 1, no answer 1"));
    }

    [Test]
    public async Task APreparationWithNoAnswerSaysSoTest()
    {
        var (code, output) = await RunAsync("prepare");

        Assert.That(code, Is.EqualTo(ProofLiveExitCodes.FAILED));
        Assert.That(output, Does.Contain("no answer came back"));
    }

    #endregion

    #region Tools

    private async Task<(int Code, string Output)> RunAsync(string line, bool environment = true)
    {
        var inner = new StringWriter();
        var leaks = new ProofLiveLeaks([MACHINE]);
        var guard = new ProofLiveGuard(inner, leaks);
        var code = await Program.RunAsync(line.Split(' ', StringSplitOptions.RemoveEmptyEntries), guard, leaks, name => environment ? Variable(name) : null, ConnectAsync,
            CancellationToken.None);
        guard.Flush();
        return (code == ProofLiveExitCodes.OK && guard.Withheld > 0 ? ProofLiveExitCodes.ALARM : code, inner.ToString());
    }

    private Task<IProofLiveServer> ConnectAsync(ProofLiveEnvironment environment, TextWriter output, CancellationToken ct)
    {
        m_connects++;
        return Task.FromResult<IProofLiveServer>(m_server);
    }

    private static string? Variable(string name)
    {
        return name switch
        {
            ProofLiveEnvironment.SERVER_VARIABLE => "https://server.example",
            ProofLiveEnvironment.IDENTITY_VARIABLE => "https://identity.example",
            ProofLiveEnvironment.KEY_VARIABLE => "wit_sk_not-a-real-key",
            _ => null
        };
    }

    private static string Items()
    {
        return Example("items.jsonl");
    }

    private static string Example(string file)
    {
        return Path.Combine(ProofLiveFixtures.EXAMPLES, file);
    }

    #endregion
}
