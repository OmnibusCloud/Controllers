using System.Text;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Lean.Real;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Confirm.Real;

/// <summary>
/// The drills of a confirmation, on Lean itself: a statement and two proofs of it, each checked
/// and exported; the statement's export under the standard policy and under one without
/// <c>Classical.choice</c>; another statement under the theorem's name. Each wrong pair is judged
/// twice: by the comparator alone, whose ending must be its fixture (the table is pinned to them),
/// and by a confirmation, whose words must be the drill's. Runs on the build server only.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofConfirmGoldenTests.DRILLS)]
[NonParallelizable]
public sealed class ProofConfirmDrillTests
{
    #region Constants

    /// <summary>Where the drills write the comparator's endings as they saw them, for the fixtures.</summary>
    public const string ENDINGS_VARIABLE = "PROOF_LEAN_CONFIRM_ENDINGS";

    private const string THEOREM = "confirm_drill";
    private const string CHALLENGE = "theorem confirm_drill (p : Prop) : Or p (Not p) := by sorry";
    private const string CHANGED = "theorem confirm_drill (p : Prop) : Or (Not p) p := by sorry";
    private const string PROOF = "theorem confirm_drill (p : Prop) : Or p (Not p) := Classical.em p";
    private const string OTHER_PROOF = "theorem confirm_drill (p : Prop) : Or p (Not p) := (Classical.em p).elim Or.inl Or.inr";

    private static readonly ProofConfirmPolicy NARROW = ProofConfirmPolicy.Of(["propext", "Quot.sound"], allowNative: false);

    // An axiom of Lean's core that no export of the drills carries: a policy that names it is
    // another policy than the one the challenge's export was made under.
    private static readonly ProofConfirmPolicy WIDE = ProofConfirmPolicy.Of([.. ProofAxioms.STANDARD, "Lean.ofReduceBool"], allowNative: false);

    #endregion

    #region Fields

    private ProofLeanSetup m_setup = null!;
    private string m_folder = null!;
    private string m_key = null!;
    private string m_changedKey = null!;
    private ProofLeanExportResult m_proof = null!;
    private ProofLeanExportResult m_otherProof = null!;
    private ProofChallengeResult m_standard = null!;
    private ProofChallengeResult m_narrow = null!;
    private ProofChallengeResult m_changed = null!;
    private IReadOnlyDictionary<string, ProofChallengeResult> m_set = null!;
    private string m_lean = "";

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        var profile = ProofLeanData.RequireProfile();
        var tooled = new ProofLeanSetup { Root = profile.Root, SearchPath = profile.SearchPath, Profile = profile.Profile, Tools = ProofConfirmTools.Require() };
        m_setup = ProofLeanData.WithPrelude(tooled, out var build);
        Assert.That(build.Built, Is.True, "the controller's Lean module was not built: " + build.Said);

        m_folder = Path.Combine(ProofLeanData.Work(), "drills");
        ProofLeanGolden.Remove(m_folder);
        var challenge = Sanitized(CHALLENGE);
        var changed = Sanitized(CHANGED);
        m_key = ProofChallengeExport.Key(ProofConfirmGoldenTests.PROFILE, challenge);
        m_changedKey = ProofChallengeExport.Key(ProofConfirmGoldenTests.PROFILE, changed);

        m_proof = Exported(challenge, PROOF, "proof");
        m_otherProof = Exported(challenge, OTHER_PROOF, "other-proof");

        m_set = ProofChallengeExport.Set(tooled, [Request(m_key, challenge, ProofConfirmPolicy.STANDARD, "standard"), Request(m_key, challenge, NARROW, "narrow"),
            Request(m_key, challenge, ProofConfirmPolicy.STANDARD, "standard-again")], degree: 2);
        m_standard = m_set[ProofConfirmPolicy.STANDARD.ChallengeExportKey(m_key)];
        m_narrow = m_set[NARROW.ChallengeExportKey(m_key)];
        m_changed = ProofChallengeExport.Run(tooled, Request(m_changedKey, changed, ProofConfirmPolicy.STANDARD, "changed"));
        foreach (var result in new[] { m_standard, m_narrow, m_changed })
            Assert.That(result.Export?.IsExported, Is.True, $"a drill's challenge is exported: {result.Export?.Reason}");
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        ProofLeanGolden.Remove(m_folder);
    }

    #endregion

    #region Drill Tests

    [Test]
    public void TheComparatorEndsEveryDrillAsItsFixtureSaysTest()
    {
        var kernel = Written("kernel.ndjson", ProofConfirmMutation.ProofIsItsStatement(File.ReadAllBytes(m_proof.Path), THEOREM));
        var cut = Written("cut.ndjson", ProofConfirmMutation.Cut(File.ReadAllBytes(m_proof.Path)));
        var drills = new (string Name, string Solution, ProofChallengeResult Challenge, ProofConfirmPolicy Policy)[]
        {
            ("accepted", m_proof.Path, m_standard, ProofConfirmPolicy.STANDARD),
            ("statement", m_proof.Path, m_changed, ProofConfirmPolicy.STANDARD),
            ("axiom", m_proof.Path, m_narrow, NARROW),
            ("kernel", kernel.Path, m_standard, ProofConfirmPolicy.STANDARD),
            ("truncated", cut.Path, m_standard, ProofConfirmPolicy.STANDARD),
            ("policy", m_proof.Path, m_standard, WIDE)
        };

        var differences = new List<string>();
        foreach (var (name, solution, challenge, policy) in drills)
        {
            var request = Request(name, new ProofConfirmExport { Path = solution, Sha256 = "", Bytes = 0 }, challenge, policy);
            var (process, output) = ProofConfirmRun.Judge(m_setup, request);
            var roots = ProofCheckRoots.For(m_setup, request.Folder, request.Folder);
            var seen = ProofCheckMessages.Normalise(ProofConfirmFixture.Text(process.ExitCode, output.Lines, process.ErrorTail), roots, cap: 1 << 16);
            var expected = File.Exists(ProofConfirmFixture.Path(name)) ? ProofConfirmFixture.Read(name).Written : "(no fixture)";
            TestContext.Out.WriteLine($"{name}: {process.Ending}, {process.Seconds:F1} s, {process.PeakMemory >> 20} MiB");
            TestContext.Out.Write(Indented(seen));
            Keep(name, seen);
            if (seen != expected)
                differences.Add($"{name}: the comparator ended otherwise than its fixture:\n{Indented(seen)}  the fixture:\n{Indented(expected)}");
        }

        differences.ForEach(difference => TestContext.Out.WriteLine(difference));
        Assert.That(differences, Is.Empty, "every drill ends as its fixture says");
    }

    [Test]
    public void AnotherValidProofInPlaceOfTheItemsOwnIsConfirmedForAConfirmationJudgesTheArtifactTest()
    {
        // A checker that returned another valid export of the same statement: v1's confirmation
        // judges the returned export against the challenge, not its making from the submitted text.
        var result = ProofConfirmRun.Run(m_setup, Request("artifact", Of(m_otherProof), m_standard, ProofConfirmPolicy.STANDARD));

        Assert.Multiple(() =>
        {
            Assert.That(m_otherProof.Sha256, Is.Not.EqualTo(m_proof.Sha256), "another proof, another export");
            Assert.That(result.Result, Is.EqualTo(ProofRunWords.CONFIRMED), result.Message);
        });
    }

    [Test]
    public void AProofsOwnExportIsConfirmedTest()
    {
        var result = ProofConfirmRun.Run(m_setup, Request("own", Of(m_proof), m_standard, ProofConfirmPolicy.STANDARD));

        Assert.That((result.Result, result.Outcome, result.Execution), Is.EqualTo((ProofRunWords.CONFIRMED, ProofResultWords.ACCEPTED, ProofResultWords.COMPLETED)), result.Message);
    }

    [Test]
    public void AChangedStatementIsRefusedAsAStatementMismatchTest()
    {
        var request = Request("statement-confirm", Of(m_proof), m_changed, ProofConfirmPolicy.STANDARD, m_changedKey);

        var result = ProofConfirmRun.Run(m_setup, request);

        Assert.That((result.Result, result.Code), Is.EqualTo((ProofRunWords.REFUSED, ProofResultWords.STATEMENT_MISMATCH)), result.Message);
    }

    [Test]
    public void AnAxiomOutsideThePolicyIsRefusedAsAxiomsRefusedTest()
    {
        var result = ProofConfirmRun.Run(m_setup, Request("axiom-confirm", Of(m_proof), m_narrow, NARROW));

        Assert.That((result.Result, result.Code), Is.EqualTo((ProofRunWords.REFUSED, ProofResultWords.AXIOMS_REFUSED)), result.Message);
    }

    [Test]
    public void AProofOfAnotherTypeIsRefusedAsKernelRejectedTest()
    {
        var kernel = Written("kernel-confirm.ndjson", ProofConfirmMutation.ProofIsItsStatement(File.ReadAllBytes(m_proof.Path), THEOREM));

        var result = ProofConfirmRun.Run(m_setup, Request("kernel-confirm", kernel, m_standard, ProofConfirmPolicy.STANDARD));

        Assert.Multiple(() =>
        {
            Assert.That(result.Refusal, Is.Empty, "the structure, the statement and the axioms pass: only a kernel refuses it");
            Assert.That((result.Result, result.Code), Is.EqualTo((ProofRunWords.REFUSED, ProofResultWords.KERNEL_REJECTED)), result.Message);
        });
    }

    [Test]
    public void ACutExportIsRefusedAsInputTest()
    {
        var cut = ProofConfirmMutation.Cut(File.ReadAllBytes(m_proof.Path));
        var written = Written("cut-confirm.ndjson", cut);

        var whole = new ProofConfirmExport { Path = written.Path, Sha256 = m_proof.Sha256, Bytes = m_proof.Bytes };

        var stated = ProofConfirmRun.Run(m_setup, Request("cut-stated", whole, m_standard, ProofConfirmPolicy.STANDARD));
        var own = ProofConfirmRun.Run(m_setup, Request("cut-own", written, m_standard, ProofConfirmPolicy.STANDARD));

        Assert.Multiple(() =>
        {
            Assert.That((stated.Refusal, stated.Execution), Is.EqualTo((ProofRunRefusals.EXPORT_SIZE_MISMATCH, ProofResultWords.NONE)), "its row states the whole export");
            Assert.That((own.Refusal, own.Execution), Is.EqualTo((ProofExportCodes.JSON_INVALID, ProofResultWords.NONE)), "its row states the cut bytes: the pre-check refuses them");
        });
    }

    [Test]
    public void AChallengesExportOfAnotherPolicyIsRefusedAsInputTest()
    {
        var wider = ProofConfirmRun.Run(m_setup, Request("policy-wide", Of(m_proof), m_standard, WIDE));
        var narrower = ProofConfirmRun.Run(m_setup, Request("policy-narrow", Of(m_proof), m_narrow, ProofConfirmPolicy.STANDARD));

        Assert.Multiple(() =>
        {
            Assert.That((wider.Refusal, wider.Execution, wider.Result), Is.EqualTo((ProofResultWords.PACKAGE_MISMATCH, ProofResultWords.NONE, "")), wider.Message);
            Assert.That((narrower.Refusal, narrower.Execution, narrower.Result), Is.EqualTo((ProofResultWords.PACKAGE_MISMATCH, ProofResultWords.NONE, "")), narrower.Message);
        });
    }

    [Test]
    public void TwoPoliciesGiveTwoChallengeExportsAndOnePolicyOneTest()
    {
        TestContext.Out.WriteLine($"the challenge's exports: standard {m_standard.Export!.Bytes} bytes, without choice {m_narrow.Export!.Bytes} bytes");

        Assert.Multiple(() =>
        {
            Assert.That(m_set, Has.Count.EqualTo(2), "three requests of one challenge under two policies: two exports");
            Assert.That(m_narrow.Export.Sha256, Is.Not.EqualTo(m_standard.Export.Sha256));
            Assert.That(m_narrow.Key, Is.EqualTo(m_standard.Key), "one challenge key");
        });
    }

    #endregion

    #region Tools

    private static ProofLangChallenge Sanitized(string text)
    {
        var challenge = ProofLangSanitizer.Challenge(text);
        Assert.That(challenge.IsAccepted, Is.True, "a drill's challenge passes the layer");
        return challenge.Value!;
    }

    /// <summary>A proof of the drill's statement, checked on the fresh path and exported under the standard policy.</summary>
    private ProofLeanExportResult Exported(ProofLangChallenge challenge, string proof, string name)
    {
        var solution = ProofLangSanitizer.Solution(challenge, proof);
        Assert.That(solution.IsAccepted, Is.True, "a drill's proof passes the layer");

        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = ProofLangHeader.CHALLENGE_MAX_HEARTBEATS };
        var item = new ProofLeanItem
        {
            Folder = Path.Combine(m_folder, name),
            Assembly = ProofLangAssembler.Assemble(header, solution.Value!),
            ImportLines = header.Imports.Count + 1,
            HardCap = ProofLeanData.HardCap()
        };
        var check = ProofLeanRun.Check(m_setup, item, module: true);
        Assert.That(check.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted), $"a drill's proof is accepted: {check.FirstError}");
        m_lean = check.Lean;

        var export = ProofCheckExports.Written(m_setup, item, check);
        Assert.That(export.IsExported, Is.True, $"a drill's proof is exported: {export.Reason}");
        return export;
    }

    private ProofChallengeRequest Request(string key, ProofLangChallenge challenge, ProofConfirmPolicy policy, string name)
    {
        return new ProofChallengeRequest
        {
            Key = key,
            Header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = ProofLangHeader.CHALLENGE_MAX_HEARTBEATS },
            Challenge = challenge,
            Folder = Path.Combine(m_folder, "challenge-" + name),
            Policy = policy
        };
    }

    private ProofConfirmRequest Request(string name, ProofConfirmExport solution, ProofChallengeResult challenge, ProofConfirmPolicy policy, string? challengeKey = null)
    {
        return new ProofConfirmRequest
        {
            Folder = Path.Combine(m_folder, "confirm-" + name),
            Theorem = THEOREM,
            ChallengeKey = challengeKey ?? m_key,
            Policy = policy,
            Solution = solution,
            Challenge = Of(challenge.Export!),
            ChallengeExportKey = challenge.ExportKey,
            Lean = m_lean.Length > 0 ? m_lean : null,
            MemoryCap = ProofConfirmGoldenTests.MEMORY_CAP
        };
    }

    private static ProofConfirmExport Of(ProofLeanExportResult export)
    {
        return new ProofConfirmExport { Path = export.Path, Sha256 = export.Sha256, Bytes = export.Bytes };
    }

    private ProofConfirmExport Written(string name, byte[] bytes)
    {
        var path = Path.Combine(m_folder, name);
        File.WriteAllBytes(path, bytes);
        return ProofConfirmFake.Export(path, bytes);
    }

    private static void Keep(string name, string seen)
    {
        if (Environment.GetEnvironmentVariable(ENDINGS_VARIABLE) is not { Length: > 0 } folder)
            return;

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".txt"), seen, new UTF8Encoding(false));
    }

    private static string Indented(string text)
    {
        return string.Concat(text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => "    " + line + "\n"));
    }

    #endregion
}
