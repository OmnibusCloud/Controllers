using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Live.Tests;

[TestFixture]
public sealed class ProofLiveArgumentsTests
{
    #region Constants

    private const string JOB = "0b6e3f3a-2d8e-4c55-8d0e-5a1d7c9b2f22";

    #endregion

    #region Verb Tests

    [TestCase("diagnostics", "Diagnostics", 0)]
    [TestCase("diagnostics --out d", "Diagnostics", 0)]
    [TestCase("prepare", "Prepare", 0)]
    [TestCase("prepare --profile lean-4.36.0-mathlib-fc4f59e5", "Prepare", 0)]
    [TestCase("preflight items.jsonl", "Preflight", 1)]
    [TestCase("preflight items.jsonl --out d", "Preflight", 1)]
    [TestCase("run items.jsonl --max-heartbeats 400000 --out d", "Run", 1)]
    [TestCase("replay-preflight m.json c.json p.zst", "ReplayPreflight", 3)]
    [TestCase("replay m.json c.json p.zst --stages full --out d", "Replay", 3)]
    [TestCase("fetch " + JOB, "Fetch", 1)]
    [TestCase("fetch " + JOB + " --out d", "Fetch", 1)]
    [TestCase("expect folder EXPECTED.json", "Expect", 2)]
    public void ParseReadsEveryVerbTest(string line, string verb, int inputs)
    {
        var arguments = ProofLiveArguments.Parse(Split(line), out var error);

        Assert.That(error, Is.Null);
        Assert.That(arguments, Is.Not.Null);
        Assert.That(arguments!.Verb, Is.EqualTo(Enum.Parse<ProofLiveVerb>(verb)));
        Assert.That(arguments.Inputs, Has.Count.EqualTo(inputs));
    }

    [TestCase("--help")]
    [TestCase("-h")]
    [TestCase("help")]
    [TestCase("run --help")]
    [TestCase("expect -h")]
    public void ParseGivesNoErrorWhenHelpIsAskedForTest(string line)
    {
        var arguments = ProofLiveArguments.Parse(Split(line), out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Is.Null);
    }

    #endregion

    #region Option Tests

    [Test]
    public void ParseReadsEveryOptionOfACheckRunByItsDocumentNameTest()
    {
        var arguments = ProofLiveArguments.Parse(Split("run items.jsonl --profile p --max-heartbeats 400000 --hard-cap 120 --axioms propext,Quot.sound --allow-native " +
                                                       "--confirm sample --confirm-rate 0.5 --recheck-rate 1 --out d"), out var error);

        Assert.That(error, Is.Null);
        var options = arguments!.CheckOptions;
        Assert.Multiple(() =>
        {
            Assert.That(arguments.Output, Is.EqualTo("d"));
            Assert.That(options.Profile, Is.EqualTo("p"));
            Assert.That(options.MaxHeartbeats, Is.EqualTo(400_000L));
            Assert.That(options.HardCapSeconds, Is.EqualTo(120));
            Assert.That(options.PermittedAxioms, Is.EqualTo(new[] { "propext", "Quot.sound" }));
            Assert.That(options.AllowNative, Is.True);
            Assert.That(options.Confirm, Is.EqualTo(ProofConfirm.Sample));
            Assert.That(options.ConfirmRate, Is.EqualTo(0.5));
            Assert.That(options.RecheckRate, Is.EqualTo(1.0));
        });
    }

    [Test]
    public void ParseLeavesAnOptionNotGivenAtItsDefaultTest()
    {
        var options = ProofLiveArguments.Parse(Split("preflight items.jsonl"), out _)!.CheckOptions;

        Assert.Multiple(() =>
        {
            Assert.That(options.Profile, Is.Empty);
            Assert.That(options.MaxHeartbeats, Is.Zero);
            Assert.That(options.HardCapSeconds, Is.Zero);
            Assert.That(options.PermittedAxioms, Is.EqualTo(ProofAxioms.STANDARD));
            Assert.That(options.AllowNative, Is.False);
            Assert.That(options.Confirm, Is.EqualTo(ProofConfirm.All));
            Assert.That(options.ConfirmRate, Is.EqualTo(ProofCheckOptionsRules.DEFAULT_CONFIRM_RATE));
            Assert.That(options.RecheckRate, Is.EqualTo(ProofCheckOptionsRules.DEFAULT_RECHECK_RATE));
        });
    }

    [Test]
    public void ParseReadsEveryOptionOfAReplayTest()
    {
        var arguments = ProofLiveArguments.Parse(Split("replay m.json c.json p.zip --stages both --axioms none --memory-cap 8192 --wall-cap 60"), out var error);

        Assert.That(error, Is.Null);
        var options = arguments!.ReplayOptions;
        Assert.Multiple(() =>
        {
            Assert.That(arguments.Inputs, Is.EqualTo(new[] { "m.json", "c.json", "p.zip" }));
            Assert.That(options.Stages, Is.EqualTo(ProofStages.Both));
            Assert.That(options.PermittedAxioms, Is.Empty);
            Assert.That(options.AllowNative, Is.False);
            Assert.That(options.MemoryCapMb, Is.EqualTo(8192));
            Assert.That(options.WallCapMinutes, Is.EqualTo(60));
        });
    }

    [Test]
    public void ParseReadsTheJobOfAFetchTest()
    {
        var arguments = ProofLiveArguments.Parse(Split("fetch " + JOB), out _);

        Assert.That(arguments!.Job, Is.EqualTo(Guid.Parse(JOB)));
    }

    [Test]
    public void ParseLeavesARangeToTheControllerTest()
    {
        var arguments = ProofLiveArguments.Parse(Split("preflight items.jsonl --max-heartbeats 99999999 --recheck-rate 7"), out var error);

        Assert.That(error, Is.Null);
        Assert.That(ProofCheckOptionsRules.Check(arguments!.CheckOptions), Has.Count.EqualTo(2));
    }

    #endregion

    #region Refusal Tests

    [TestCase("", "no verb")]
    [TestCase("check items.jsonl", "is not a verb")]
    [TestCase("run", "takes 1 argument")]
    [TestCase("run a.jsonl b.jsonl", "takes 1 argument")]
    [TestCase("replay m.json c.json", "takes 3 argument")]
    [TestCase("expect folder", "takes 2 argument")]
    [TestCase("run items.jsonl --stages full", "is not an option of run")]
    [TestCase("replay m c p --max-heartbeats 5", "is not an option of replay")]
    [TestCase("diagnostics --profile p", "is not an option of diagnostics")]
    [TestCase("expect f e --out d", "is not an option of expect")]
    [TestCase("run items.jsonl --hard-cap 60 --hard-cap 70", "given twice")]
    [TestCase("run items.jsonl --allow-native --allow-native", "given twice")]
    [TestCase("run items.jsonl --hard-cap", "needs a value")]
    [TestCase("run items.jsonl --hard-cap --out d", "needs a value")]
    [TestCase("run items.jsonl --hard-cap sixty", "must be a whole number")]
    [TestCase("run items.jsonl --max-heartbeats 1e6", "must be a whole number")]
    [TestCase("run items.jsonl --recheck-rate half", "must be a number")]
    [TestCase("run items.jsonl --recheck-rate NaN", "must be a number")]
    [TestCase("run items.jsonl --confirm some", "must be all|sample")]
    [TestCase("replay m c p --stages quick", "must be full|fast|both")]
    [TestCase("replay m c p --memory-cap 8GB", "must be a whole number")]
    [TestCase("fetch 12345", "is not a job id")]
    public void ParseRefusesAWrongCommandLineWithASentenceTest(string line, string sentence)
    {
        var arguments = ProofLiveArguments.Parse(Split(line), out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error, Does.Contain(sentence));
    }

    [Test]
    public void ARefusalRepeatsAtMost64CharactersOfTheArgumentTest()
    {
        var arguments = ProofLiveArguments.Parse(["run", "items.jsonl", "--hard-cap", new string('9', 500)], out var error);

        Assert.That(arguments, Is.Null);
        Assert.That(error!.Length, Is.LessThan(200));
    }

    #endregion

    #region Tools

    private static string[] Split(string line)
    {
        return line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    #endregion
}
