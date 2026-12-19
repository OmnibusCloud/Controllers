namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// The words the documents a lab reads are written with beside the words of a result and of a run
/// (<see cref="ProofResultWords"/>, <see cref="ProofRunWords"/>, <see cref="ProofRunRefusals"/>):
/// each document's name, the mode of a run, the field of an item a refusal is about, the kernels and
/// the programs, the platforms, the kinds of compiled file a profile names, and the fixed values of
/// the capabilities document. The lists keep the order the documents give them.
/// </summary>
public static class ProofDocumentWords
{
    #region Constants

    /// <summary>The results of a <c>check</c> run: one JSON line an item of the set.</summary>
    public const string RESULTS = "proof-results/1";

    /// <summary>The certificate of a <c>replay</c>.</summary>
    public const string CERTIFICATE = "proof-certificate/1";

    /// <summary>The report of a run, either mode.</summary>
    public const string REPORT = "proof-report/1";

    /// <summary>The integrity document of a run, either mode.</summary>
    public const string INTEGRITY = "proof-integrity/1";

    /// <summary>The provenance of a run, either mode.</summary>
    public const string PROVENANCE = "proof-provenance/1";

    /// <summary>A trusted environment of a Mathlib revision.</summary>
    public const string PROFILE = "proof-profile/1";

    /// <summary>What a form needs without a run.</summary>
    public const string CAPABILITIES = "proof-capabilities/1";

    /// <summary>The manifest a <c>replay</c> takes: the submitter's declaration of what was built.</summary>
    public const string REPLAY_MANIFEST = "proof-replay-manifest/1";

    /// <summary>The challenge a <c>replay</c> takes: the trusted statement.</summary>
    public const string CHALLENGE = "proof-challenge/1";

    /// <summary>Mode: items checked against a pinned profile.</summary>
    public const string CHECK = ProofResultWords.CHECK;

    /// <summary>Mode: a built project's export replayed and certified.</summary>
    public const string REPLAY = "replay";

    /// <summary>The field of an item a refusal is about: the challenge.</summary>
    public const string FIELD_CHALLENGE = "challenge";

    /// <summary>The field of an item a refusal is about: the solution.</summary>
    public const string FIELD_SOLUTION = "solution";

    /// <summary>The kernel <c>compare</c> runs: Lean's own, inside the comparator.</summary>
    public const string KERNEL_LEAN = "lean";

    /// <summary>The kernel <c>kernel</c> runs: nanoda.</summary>
    public const string KERNEL_NANODA = "nanoda";

    /// <summary>The program of <c>compare</c> (and of a <c>check</c> row's confirmation).</summary>
    public const string PROGRAM_COMPARATOR = "lake comparator";

    /// <summary>The program of <c>kernel</c>.</summary>
    public const string PROGRAM_NANODA = "nanoda_bin";

    /// <summary>The comparator's function the compiled form's statement check runs alone: the part of <c>lake comparator</c> before its kernels.</summary>
    public const string CHECK_FUNCTION = "Lake.Check.verifyMatch.verifyCompare";

    /// <summary>The program of the fast stage, one process a module.</summary>
    public const string PROGRAM_LEANCHECKER = "leanchecker";

    /// <summary>The one exporter a <c>replay</c> reads.</summary>
    public const string EXPORTER = "lean4export";

    /// <summary>The archive the compiled form's files come in.</summary>
    public const string ZIP = "zip";

    /// <summary>A kind of compiled file of an environment: <c>.olean</c>.</summary>
    public const string OLEAN = "olean";

    /// <summary>A kind of compiled file of an environment: <c>.olean.server</c>.</summary>
    public const string OLEAN_SERVER = "olean_server";

    /// <summary>A kind of compiled file of an environment: <c>.olean.private</c>.</summary>
    public const string OLEAN_PRIVATE = "olean_private";

    /// <summary>A kind of compiled file of an environment: <c>.ir</c>.</summary>
    public const string IR = "ir";

    /// <summary>The platform of Windows on x64.</summary>
    public const string WIN_X64 = "win-x64";

    /// <summary>The platform of Linux on x64.</summary>
    public const string LINUX_X64 = "linux-x64";

    /// <summary>The platform of macOS on Apple silicon.</summary>
    public const string OSX_ARM64 = "osx-arm64";

    /// <summary>The priority a node runs the controller's processes at.</summary>
    public const string BELOW_NORMAL = "below_normal";

    /// <summary>The unit a node's benchmark of the controller is stated in.</summary>
    public const string BENCHMARK_UNIT = "proof-bench@v1";

    /// <summary>The earliest Lean version a <c>replay</c> takes.</summary>
    public const string LEAN_MIN = "4.35.0";

    /// <summary>The modes of a run.</summary>
    public static readonly IReadOnlyList<string> MODES = [CHECK, REPLAY];

    /// <summary>The fields of an item a refusal is about; empty for the row itself.</summary>
    public static readonly IReadOnlyList<string> FIELDS = [FIELD_CHALLENGE, FIELD_SOLUTION, ""];

    /// <summary>The kernels, in the order of the verifications that run them.</summary>
    public static readonly IReadOnlyList<string> KERNELS = [KERNEL_LEAN, KERNEL_NANODA];

    /// <summary>The verifications of the full stage, in the order a certificate lists them.</summary>
    public static readonly IReadOnlyList<string> FULL_VERIFICATIONS = [ProofResultWords.COMPARE, ProofResultWords.KERNEL];

    /// <summary>The kinds of compiled file a profile's environment names a digest of.</summary>
    public static readonly IReadOnlyList<string> KINDS = [OLEAN, OLEAN_SERVER, OLEAN_PRIVATE, IR];

    /// <summary>The platforms the controller runs on.</summary>
    public static readonly IReadOnlyList<string> PLATFORMS = [WIN_X64, LINUX_X64, OSX_ARM64];

    /// <summary>The executions of a copy that did not complete: the integrity document counts them, and none is a lie.</summary>
    public static readonly IReadOnlyList<string> FAILURES = [.. ProofResultWords.EXECUTIONS.Where(execution => execution != ProofResultWords.COMPLETED)];

    #endregion
}
