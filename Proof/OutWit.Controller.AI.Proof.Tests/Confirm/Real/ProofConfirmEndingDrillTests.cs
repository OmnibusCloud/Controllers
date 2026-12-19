using System.Text;
using System.Text.Json.Nodes;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Lean.Real;

namespace OutWit.Controller.AI.Proof.Tests.Confirm.Real;

/// <summary>
/// What the toolchain's comparator really writes: each ending of the table provoked from it, and
/// the endings the table does not name, on exports made wrong on purpose and given to it alone (no
/// input is held to its record first). What it wrote must be its fixture, line for line, on every
/// platform: the table is pinned to those files. The endings as seen are kept, so a fixture is only
/// ever what the comparator wrote. Runs on the build server only.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofConfirmGoldenTests.DRILLS)]
[NonParallelizable]
public sealed class ProofConfirmEndingDrillTests
{
    #region Constants

    /// <summary>Where the drills write the comparator's endings as they saw them, for the fixtures.</summary>
    public const string ENDINGS_VARIABLE = "PROOF_LEAN_CONFIRM_ENDINGS";

    private const string THEOREM = ProofConfirmDrillSet.THEOREM;

    #endregion

    #region Fields

    private ProofConfirmDrillSet m_set = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        m_set = ProofConfirmDrillSet.Require();
    }

    #endregion

    #region Ending Tests

    [TestCaseSource(typeof(ProofConfirmFixture), nameof(ProofConfirmFixture.NAMES))]
    public void TheComparatorEndsTheDrillAsItsFixtureSaysTest(string name)
    {
        var (request, setup, configuration) = Drill(name);

        var (process, output) = ProofConfirmRun.Judge(setup, request, configuration);
        var roots = ProofCheckRoots.For(setup, request.Folder, request.Folder);
        var seen = ProofCheckMessages.Normalise(ProofConfirmFixture.Text(process.ExitCode, output.Lines, process.ErrorTail), roots, cap: 1 << 16);
        Keep(name, seen);
        TestContext.Out.WriteLine($"{name}: {process.Ending}, {process.Seconds:F2} s, {process.PeakMemory >> 20} MiB\n{seen}");

        Assert.Multiple(() =>
        {
            Assert.That(process.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(seen, Is.EqualTo(File.Exists(ProofConfirmFixture.Path(name)) ? ProofConfirmFixture.Read(name).Written : "(no fixture)"));
        });
    }

    #endregion

    #region Tools

    /// <summary>The exports, the policy, the setup and the configuration of a drill, by its fixture's name.</summary>
    private (ProofConfirmRequest Request, ProofLeanSetup Setup, string? Configuration) Drill(string name)
    {
        var proof = ProofConfirmDrillSet.Of(m_set.Proof);
        var standard = ProofConfirmPolicy.STANDARD;
        var bare = new ProofLeanSetup { Root = m_set.Setup.Root };
        return name switch
        {
            "accepted" => Judged(name, proof, m_set.Standard, standard),
            "statement" => Judged(name, proof, m_set.Changed, standard),
            "constant" => Judged(name, m_set.Wrong(name, export => ProofConfirmMutation.OtherHints(export, "Nat.add")), m_set.Standard, standard),
            "missing" => Judged(name, m_set.Wrong(name, export => ProofConfirmMutation.Without(export, THEOREM)), m_set.Standard, standard),
            "axiom" => Judged(name, proof, m_set.Narrow, ProofConfirmDrillSet.NARROW),
            "native" => Judged(name, ProofConfirmDrillSet.Of(m_set.Native), m_set.NativeChallenge, ProofConfirmDrillSet.ALLOW_NATIVE, ProofConfirmDrillSet.NATIVE_THEOREM),
            "kernel" => Judged(name, m_set.Wrong(name, export => ProofConfirmMutation.ProofIsItsStatement(export, THEOREM)), m_set.Standard, standard),
            "policy" => Judged(name, proof, m_set.Standard, ProofConfirmDrillSet.WIDE),
            "native-named" => NativeNamed(name),
            "primitive" => Judged(name, proof, WithoutPrimitive(), standard),
            "tools" => (Judged(name, proof, m_set.Standard, standard).Request, bare, null),
            "truncated" => Judged(name, m_set.Wrong(name, ProofConfirmMutation.Cut), m_set.Standard, standard),
            "kind" => Judged(name, m_set.Wrong(name, export => ProofConfirmMutation.TheoremIsAnAxiom(export, THEOREM)), m_set.Standard, standard),
            "no-theorem" => Judged(name, m_set.Wrong(name, export => ProofConfirmMutation.TheoremIsAnAxiom(export, THEOREM)), ChallengeIsAnAxiom(), standard),
            "dependency" => Judged(name, m_set.Wrong(name, export => ProofConfirmMutation.Without(export, "Classical.em")), m_set.Standard, standard),
            "part" => Judged(name, m_set.Wrong(name, export => ProofConfirmMutation.Without(export, "Or")), m_set.Standard, standard),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "A fixture without its drill.")
        };
    }

    private (ProofConfirmRequest Request, ProofLeanSetup Setup, string? Configuration) Judged(string name, ProofConfirmExport solution, ProofChallengeResult challenge, ProofConfirmPolicy policy, string theorem = THEOREM)
    {
        return (m_set.Request("raw-" + name, solution, challenge, policy, theorem), m_set.Setup, null);
    }

    /// <summary>The native proof judged with its axiom named to the comparator, as no confirmation of the controller's does.</summary>
    private (ProofConfirmRequest Request, ProofLeanSetup Setup, string? Configuration) NativeNamed(string name)
    {
        var (request, setup, _) = Judged(name, ProofConfirmDrillSet.Of(m_set.Native), m_set.NativeChallenge, ProofConfirmDrillSet.ALLOW_NATIVE, ProofConfirmDrillSet.NATIVE_THEOREM);
        var configuration = JsonNode.Parse(ProofConfirmRun.Configuration(request))!;
        foreach (var axiom in m_set.NativeAxioms)
            configuration["permitted_axioms"]!.AsArray().Add(axiom);

        return (request, setup, configuration.ToJsonString());
    }

    /// <summary>The challenge's export without a primitive of the kernel.</summary>
    private ProofChallengeResult WithoutPrimitive()
    {
        return Challenge("primitive-challenge", export => ProofConfirmMutation.Without(export, "Nat.gcd"));
    }

    /// <summary>The challenge's export with its theorem declared as an axiom.</summary>
    private ProofChallengeResult ChallengeIsAnAxiom()
    {
        return Challenge("no-theorem-challenge", export => ProofConfirmMutation.TheoremIsAnAxiom(export, THEOREM));
    }

    private ProofChallengeResult Challenge(string name, Func<byte[], byte[]> change)
    {
        var wrong = m_set.Wrong(name, change, m_set.Standard.Export);
        return new ProofChallengeResult
        {
            Key = m_set.Standard.Key,
            ExportKey = m_set.Standard.ExportKey,
            Verdict = m_set.Standard.Verdict,
            Execution = m_set.Standard.Execution,
            Export = new ProofLeanExportResult { Outcome = ProofLeanExportOutcome.Exported, Path = wrong.Path, Sha256 = wrong.Sha256, Bytes = wrong.Bytes }
        };
    }

    private static void Keep(string name, string seen)
    {
        if (Environment.GetEnvironmentVariable(ENDINGS_VARIABLE) is not { Length: > 0 } folder)
            return;

        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".txt"), seen, new UTF8Encoding(false));
    }

    #endregion
}
