using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Confirm.Real;

/// <summary>
/// What the drills of a confirmation judge, made once a test run by Lean itself: a statement with
/// two proofs of it, each checked and exported; the statement's export under the standard policy and
/// under one without <c>Classical.choice</c>; another statement under the theorem's name; a
/// statement proved by a native evaluation, checked and exported with its axiom permitted; and a
/// statement with a pattern, its export and another such statement's.
/// </summary>
internal sealed class ProofConfirmDrillSet
{
    #region Constants

    /// <summary>The theorem of the drills.</summary>
    public const string THEOREM = "confirm_drill";

    /// <summary>The theorem proved by a native evaluation.</summary>
    public const string NATIVE_THEOREM = "confirm_native";

    /// <summary>The theorem whose statement holds a pattern, of which Lean makes a constant of its own.</summary>
    public const string PATTERN_THEOREM = "confirm_pattern";

    private const string CHALLENGE = "theorem confirm_drill (p : Prop) : Or p (Not p) := by sorry";
    private const string CHANGED = "theorem confirm_drill (p : Prop) : Or (Not p) p := by sorry";
    private const string PROOF = "theorem confirm_drill (p : Prop) : Or p (Not p) := Classical.em p";
    private const string OTHER_PROOF = "theorem confirm_drill (p : Prop) : Or p (Not p) := (Classical.em p).elim Or.inl Or.inr";
    private const string NATIVE_CHALLENGE = "theorem confirm_native : 2 ^ 20 % 7 = 4 := by sorry";
    private const string NATIVE_PROOF = "by native_decide";
    private const string PATTERN = "theorem confirm_pattern (x : Prod Nat Nat) : (match x with | (a, b) => a + b) = (match x with | (a, b) => a + b) := by sorry";
    private const string OTHER_PATTERN = "theorem confirm_pattern (x : Prod Nat Nat) : (match x with | (a, b) => b + a) = (match x with | (a, b) => b + a) := by sorry";
    private const string PATTERN_PROOF = "by rfl";

    /// <summary>A policy without <c>Classical.choice</c>, which the drills' proofs rest on.</summary>
    public static readonly ProofConfirmPolicy NARROW = ProofConfirmPolicy.Of(["propext", "Quot.sound"], allowNative: false);

    /// <summary>A policy that names an axiom no environment of the drills has.</summary>
    public static readonly ProofConfirmPolicy WIDE = ProofConfirmPolicy.Of([.. ProofAxioms.STANDARD, "Acme.other"], allowNative: false);

    /// <summary>The standard policy of a job that allows native evaluations.</summary>
    public static readonly ProofConfirmPolicy ALLOW_NATIVE = ProofConfirmPolicy.Of(ProofAxioms.STANDARD, allowNative: true);

    #endregion

    #region Fields

    private static readonly object LOCK = new();
    private static ProofConfirmDrillSet? m_set;

    private readonly ProofLeanSetup m_tooled;
    private readonly string m_folder;

    #endregion

    #region Constructors

    private ProofConfirmDrillSet()
    {
        var profile = ProofLeanData.RequireProfile();
        m_tooled = new ProofLeanSetup { Root = profile.Root, SearchPath = profile.SearchPath, Profile = profile.Profile, Tools = ProofConfirmTools.Require() };
        Setup = ProofLeanData.WithPrelude(m_tooled, out var build);
        Assert.That(build.Built, Is.True, "the controller's Lean module was not built: " + build.Said);

        m_folder = Path.Combine(ProofLeanData.Work(), "drills");
        ProofLeanGolden.Remove(m_folder);
        Directory.CreateDirectory(m_folder);

        var challenge = Sanitized(CHALLENGE);
        Proof = Exported(challenge, PROOF, "proof", ProofLeanItem.STANDARD_AXIOMS, ProofCheckVerdict.Accepted).Export!;
        OtherProof = Exported(challenge, OTHER_PROOF, "other-proof", ProofLeanItem.STANDARD_AXIOMS, ProofCheckVerdict.Accepted).Export!;

        Policies = ProofChallengeExport.Set(m_tooled,
            [Challenge(CHALLENGE, ProofConfirmPolicy.STANDARD, "standard"), Challenge(CHALLENGE, NARROW, "narrow"), Challenge(CHALLENGE, ProofConfirmPolicy.STANDARD, "again")], degree: 2);
        Standard = Policies[ProofConfirmPolicy.STANDARD.ChallengeExportKey(Key(challenge))];
        Narrow = Policies[NARROW.ChallengeExportKey(Key(challenge))];
        Changed = ProofChallengeExport.Run(m_tooled, Challenge(CHANGED, ProofConfirmPolicy.STANDARD, "changed"));

        // The native proof as a job that allows it would have it: refused under the standard axioms, which names
        // the axiom the evaluation left, then accepted with that axiom permitted, and exported.
        var native = Sanitized(NATIVE_CHALLENGE);
        NativeAxioms = Exported(native, NATIVE_PROOF, "native-refused", ProofLeanItem.STANDARD_AXIOMS, ProofCheckVerdict.AxiomsRefused).Check.RefusedAxioms;
        Native = Exported(native, NATIVE_PROOF, "native", new HashSet<string>([.. ProofLeanItem.STANDARD_AXIOMS, .. NativeAxioms], StringComparer.Ordinal), ProofCheckVerdict.Accepted).Export!;
        NativeChallenge = ProofChallengeExport.Run(m_tooled, Challenge(NATIVE_CHALLENGE, ALLOW_NATIVE, "native"));

        Pattern = Exported(Sanitized(PATTERN), PATTERN_PROOF, "pattern", ProofLeanItem.STANDARD_AXIOMS, ProofCheckVerdict.Accepted).Export!;
        PatternChallenge = ProofChallengeExport.Run(m_tooled, Challenge(PATTERN, ProofConfirmPolicy.STANDARD, "pattern"));
        OtherPattern = ProofChallengeExport.Run(m_tooled, Challenge(OTHER_PATTERN, ProofConfirmPolicy.STANDARD, "other-pattern"));

        foreach (var result in new[] { Standard, Narrow, Changed, NativeChallenge, PatternChallenge, OtherPattern })
            Assert.That(result.Export?.IsExported, Is.True, $"a drill's challenge is exported: {result.Export?.Reason} {result.FirstError}");
    }

    #endregion

    #region Functions

    /// <summary>The set, made the first time it is asked for in a test run. Ignores the calling test where there is no Lean (fails it on the build server).</summary>
    /// <returns>The set.</returns>
    public static ProofConfirmDrillSet Require()
    {
        lock (LOCK)
            return m_set ??= new ProofConfirmDrillSet();
    }

    /// <summary>A confirmation of a drill: the candidate's export against a challenge's under a policy, the records as given.</summary>
    /// <param name="name">The drill's name, which its folder takes.</param>
    /// <param name="solution">The candidate's export, with what its row states.</param>
    /// <param name="challenge">The challenge's export.</param>
    /// <param name="policy">The policy of the confirmation.</param>
    /// <param name="theorem">The theorem.</param>
    /// <param name="wallCap">The wall-clock cap; null: the confirmation's own.</param>
    /// <returns>The request.</returns>
    public ProofConfirmRequest Request(string name, ProofConfirmExport solution, ProofChallengeResult challenge, ProofConfirmPolicy policy, string theorem = THEOREM, TimeSpan? wallCap = null)
    {
        return new ProofConfirmRequest
        {
            Folder = Path.Combine(m_folder, "confirm-" + name),
            Theorem = theorem,
            ChallengeKey = challenge.Key,
            Policy = policy,
            Solution = solution,
            Challenge = Of(challenge.Export!),
            ChallengeExportKey = challenge.ExportKey,
            Lean = Lean,
            WallCap = wallCap ?? ProofConfirmRequest.DEFAULT_WALL_CAP,
            MemoryCap = ProofConfirmGoldenTests.MEMORY_CAP
        };
    }

    /// <summary>The drills' statement elaborated alone and exported under a policy.</summary>
    /// <param name="policy">The policy.</param>
    /// <param name="name">The folder's name.</param>
    /// <returns>The elaboration and its export.</returns>
    public ProofChallengeResult Under(ProofConfirmPolicy policy, string name)
    {
        return ProofChallengeExport.Run(m_tooled, Challenge(CHALLENGE, policy, name));
    }

    /// <summary>An export's record as its maker stated it.</summary>
    /// <param name="export">The export.</param>
    /// <returns>The record.</returns>
    public static ProofConfirmExport Of(ProofLeanExportResult export)
    {
        return new ProofConfirmExport { Path = export.Path, Sha256 = export.Sha256, Bytes = export.Bytes };
    }

    /// <summary>Writes an export made wrong, with the record a checker that returned it would state.</summary>
    /// <param name="name">The file's name.</param>
    /// <param name="change">What is done to the bytes.</param>
    /// <param name="export">The export it is made of; null: the drill's proof.</param>
    /// <returns>The record.</returns>
    public ProofConfirmExport Wrong(string name, Func<byte[], byte[]> change, ProofLeanExportResult? export = null)
    {
        var path = Path.Combine(m_folder, name + ".ndjson");
        var bytes = change(File.ReadAllBytes((export ?? Proof).Path));
        File.WriteAllBytes(path, bytes);
        return ProofConfirmFake.Export(path, bytes);
    }

    #endregion

    #region Tools

    private static ProofLangChallenge Sanitized(string text)
    {
        var challenge = ProofLangSanitizer.Challenge(text);
        Assert.That(challenge.IsAccepted, Is.True, "a drill's challenge passes the layer");
        return challenge.Value!;
    }

    private static string Key(ProofLangChallenge challenge)
    {
        return ProofChallengeExport.Key(ProofConfirmGoldenTests.PROFILE, challenge);
    }

    private ProofChallengeRequest Challenge(string text, ProofConfirmPolicy policy, string name)
    {
        var challenge = Sanitized(text);
        return new ProofChallengeRequest
        {
            Key = Key(challenge),
            Header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = ProofLangHeader.CHALLENGE_MAX_HEARTBEATS },
            Challenge = challenge,
            Folder = Path.Combine(m_folder, "challenge-" + name),
            Policy = policy
        };
    }

    /// <summary>A proof checked on the fresh path under a set of permitted axioms, held to its verdict, and exported when it is accepted.</summary>
    private (ProofCheckResult Check, ProofLeanExportResult? Export) Exported(ProofLangChallenge challenge, string proof, string name, IReadOnlySet<string> axioms, ProofCheckVerdict verdict)
    {
        var solution = ProofLangSanitizer.Solution(challenge, proof);
        Assert.That(solution.IsAccepted, Is.True, "a drill's proof passes the layer");

        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = ProofLangHeader.CHALLENGE_MAX_HEARTBEATS };
        var item = new ProofLeanItem
        {
            Folder = Path.Combine(m_folder, name),
            Assembly = ProofLangAssembler.Assemble(header, solution.Value!),
            ImportLines = header.Imports.Count + 1,
            HardCap = ProofLeanData.HardCap(),
            PermittedAxioms = axioms
        };
        var check = ProofLeanRun.Check(Setup, item, module: true);
        Assert.That(check.Verdict, Is.EqualTo(verdict), $"the drill {name}: {check.FirstError}");
        if (verdict != ProofCheckVerdict.Accepted)
            return (check, null);

        Lean = check.Lean;
        var export = ProofCheckExports.Written(Setup, item, check);
        Assert.That(export.IsExported, Is.True, $"the drill {name} is exported: {export.Reason}");
        return (check, export);
    }

    #endregion

    #region Properties

    /// <summary>The toolchain, the profile, the controller's module and the comparator's tools.</summary>
    public ProofLeanSetup Setup { get; }

    /// <summary>Lean's version, as the checks' reports state it.</summary>
    public string Lean { get; private set; } = "";

    /// <summary>The export of the statement's proof.</summary>
    public ProofLeanExportResult Proof { get; }

    /// <summary>The export of another proof of the statement.</summary>
    public ProofLeanExportResult OtherProof { get; }

    /// <summary>The statement's exports under two policies, by their keys: three requests, one of them a repeat.</summary>
    public IReadOnlyDictionary<string, ProofChallengeResult> Policies { get; }

    /// <summary>The statement's export under the standard policy.</summary>
    public ProofChallengeResult Standard { get; }

    /// <summary>The statement's export under the policy without <c>Classical.choice</c>.</summary>
    public ProofChallengeResult Narrow { get; }

    /// <summary>The export of another statement under the theorem's name.</summary>
    public ProofChallengeResult Changed { get; }

    /// <summary>The axioms the native evaluation left, by their names.</summary>
    public IReadOnlyList<string> NativeAxioms { get; }

    /// <summary>The export of the proof by a native evaluation.</summary>
    public ProofLeanExportResult Native { get; }

    /// <summary>The export of the statement proved by a native evaluation, under the policy that allows it.</summary>
    public ProofChallengeResult NativeChallenge { get; }

    /// <summary>The export of the proof of the statement with a pattern.</summary>
    public ProofLeanExportResult Pattern { get; }

    /// <summary>The export of the statement with a pattern.</summary>
    public ProofChallengeResult PatternChallenge { get; }

    /// <summary>The export of another statement with a pattern, under the same theorem's name.</summary>
    public ProofChallengeResult OtherPattern { get; }

    #endregion
}
