namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The words of what a program came to, in lower case, as a node's result and a verification
/// name them: the mathematical outcome, how a program ended, a <c>check</c> row's verdict, the
/// process path and the class of its first error, which verification a result is of, the sandbox,
/// a node's faults and why a node runs as many Lean processes as it does. A host holds every
/// result a node returns to these lists; a word outside them is no answer.
/// </summary>
public static class ProofResultWords
{
    #region Constants

    /// <summary>The word of a member that is not there: no verdict, no path, no execution, no sandbox.</summary>
    public const string NONE = "none";

    /// <summary>The most characters of a message a document carries, after it was normalised.</summary>
    public const int MAX_MESSAGE_CHARACTERS = 1_024;

    /// <summary>Outcome and verdict: the statement check passed, the axioms are within the policy, and the kernels accepted the proof terms (a <c>check</c> row: Lean accepted the solution).</summary>
    public const string ACCEPTED = "accepted";

    /// <summary>Outcome: a kernel rejected the proof terms with an ending the controller classifies as a rejection.</summary>
    public const string KERNEL_REJECTED = "kernel_rejected";

    /// <summary>Outcome and verdict: the project's theorem, or the solution's declaration, is not the challenge's.</summary>
    public const string STATEMENT_MISMATCH = "statement_mismatch";

    /// <summary>Outcome and verdict: an axiom outside the permitted ones.</summary>
    public const string AXIOMS_REFUSED = "axioms_refused";

    /// <summary>Outcome and verdict: no mathematical answer (the run did not complete, the input was refused, a dispute stands, the stages disagree).</summary>
    public const string UNDETERMINED = "undetermined";

    /// <summary>Verdict: Lean reported an error about the solution, the elaborator's or the kernel's.</summary>
    public const string REJECTED = "rejected";

    /// <summary>Verdict: the solution rests on <c>sorryAx</c>.</summary>
    public const string INCOMPLETE = "incomplete";

    /// <summary>Verdict: the challenge does not elaborate on the profile.</summary>
    public const string CHALLENGE_ERROR = "challenge_error";

    /// <summary>Verdict: the solution reached its budget of heartbeats.</summary>
    public const string BUDGET = "budget";

    /// <summary>Execution: the program ended by itself with an ending the controller classifies.</summary>
    public const string COMPLETED = "completed";

    /// <summary>Execution: the program could not start, or refused its input as a matter of the node's setup.</summary>
    public const string UNSUPPORTED = "unsupported";

    /// <summary>Execution: the wall cap ended the whole process tree.</summary>
    public const string TIMEOUT = "timeout";

    /// <summary>Execution: the memory cap ended the whole process tree, by the controller's own record that the cap acted.</summary>
    public const string MEMORY_CAP = "memory_cap";

    /// <summary>Execution: the program died by a signal or an exception, or ended in a way the controller does not classify.</summary>
    public const string CRASHED = "crashed";

    /// <summary>Execution: the job was cancelled while the copy ran.</summary>
    public const string CANCELLED = "cancelled";

    /// <summary>Execution: the copy never ran (no machine took it, its toolchain or profile could not be had, no answer came back).</summary>
    public const string UNAVAILABLE = "unavailable";

    /// <summary>Path: a pooled Lean process gave the settled answer.</summary>
    public const string POOL = "pool";

    /// <summary>Path: a fresh Lean process gave the settled answer.</summary>
    public const string FRESH = "fresh";

    /// <summary>The first error's class: a name Lean does not know.</summary>
    public const string UNKNOWN_IDENTIFIER = "unknown_identifier";

    /// <summary>The first error's class: a term of another type.</summary>
    public const string TYPE_MISMATCH = "type_mismatch";

    /// <summary>The first error's class: goals left open.</summary>
    public const string UNSOLVED_GOALS = "unsolved_goals";

    /// <summary>The first error's class: a tactic that failed.</summary>
    public const string TACTIC_FAILED = "tactic_failed";

    /// <summary>The first error's class: Lean's parser.</summary>
    public const string SYNTAX = "syntax";

    /// <summary>The first error's class: any other.</summary>
    public const string OTHER = "other";

    /// <summary>Verification: an item elaborated by a <c>check</c> package.</summary>
    public const string CHECK = "check";

    /// <summary>Verification: an accepted item's export judged against its challenge's export.</summary>
    public const string CONFIRM = "confirm";

    /// <summary>Verification: an item settled on one machine's word checked again.</summary>
    public const string RECHECK = "recheck";

    /// <summary>Verification: the challenge elaborated and exported.</summary>
    public const string CHALLENGE_EXPORT = "challenge_export";

    /// <summary>Verification: a replay profile made from Mathlib's cache.</summary>
    public const string PROFILE = "profile";

    /// <summary>Verification: the compiled form's files exported.</summary>
    public const string EXPORT_COMPILED = "export_compiled";

    /// <summary>Verification: the compiled form's modules replayed (the fast stage).</summary>
    public const string FAST = "fast";

    /// <summary>Verification: the comparator's statement check, axiom audit and replay in Lean's kernel.</summary>
    public const string COMPARE = "compare";

    /// <summary>Verification: the second kernel's replay of the export.</summary>
    public const string KERNEL = "kernel";

    /// <summary>Sandbox: the controller's bubblewrap on Linux around the program's whole tree.</summary>
    public const string BWRAP = "bwrap";

    /// <summary>Node fault: the node runs another controller version than the package asks for.</summary>
    public const string VERSION_MISMATCH = "version_mismatch";

    /// <summary>Node fault: the package is not one (no blob, no count, a member out of range).</summary>
    public const string PACKAGE_INVALID = "package_invalid";

    /// <summary>Node fault: the package carries no ticket in the form of one.</summary>
    public const string TICKET_INVALID = "ticket_invalid";

    /// <summary>Node fault: the package holds more than a node takes.</summary>
    public const string PACKAGE_TOO_LARGE = "package_too_large";

    /// <summary>Node fault: the blob is not the SHA-256 the package names.</summary>
    public const string PACKAGE_HASH_MISMATCH = "package_hash_mismatch";

    /// <summary>Node fault: the blob cannot be read.</summary>
    public const string PACKAGE_UNREADABLE = "package_unreadable";

    /// <summary>Node fault: the blob does not hold what the package names.</summary>
    public const string PACKAGE_MISMATCH = "package_mismatch";

    /// <summary>Node fault: the node cannot hold the package's memory cap now.</summary>
    public const string MEMORY_INSUFFICIENT = "memory_insufficient";

    /// <summary>Node fault: the node has not the disk the package needs.</summary>
    public const string DISK_INSUFFICIENT = "disk_insufficient";

    /// <summary>Node fault: the toolchain could not be had and verified.</summary>
    public const string TOOLCHAIN_UNAVAILABLE = "toolchain_unavailable";

    /// <summary>Node fault, and a refusal of a certificate: the profile could not be had, or two machines did not agree on its manifest.</summary>
    public const string PROFILE_UNAVAILABLE = "profile_unavailable";

    /// <summary>Node fault: a blob could not be downloaded.</summary>
    public const string DOWNLOAD_FAILED = "download_failed";

    /// <summary>Node fault: the result could not be uploaded.</summary>
    public const string UPLOAD_FAILED = "upload_failed";

    /// <summary>Why the degree is what it is: the machine's cores.</summary>
    public const string CORES = "cores";

    /// <summary>Why the degree is what it is: the controller's own cap on processes.</summary>
    public const string CAP = "cap";

    /// <summary>Why the degree is what it is: the machine's memory.</summary>
    public const string MEMORY = "memory";

    /// <summary>Why the degree is what it is: the machine's commit limit (Windows).</summary>
    public const string COMMIT = "commit";

    /// <summary>Why the degree is what it is: the machine reported no memory figure to size it by.</summary>
    public const string NO_MEMORY = "no_memory";

    /// <summary>The mathematical outcomes of a verification, a stage and a certificate.</summary>
    public static readonly IReadOnlyList<string> OUTCOMES = [ACCEPTED, KERNEL_REJECTED, STATEMENT_MISMATCH, AXIOMS_REFUSED, UNDETERMINED];

    /// <summary>The executions of a copy, a verification and a certificate.</summary>
    public static readonly IReadOnlyList<string> EXECUTIONS = [COMPLETED, UNSUPPORTED, TIMEOUT, MEMORY_CAP, CRASHED, CANCELLED, UNAVAILABLE];

    /// <summary>The verdicts of a <c>check</c> row.</summary>
    public static readonly IReadOnlyList<string> VERDICTS = [ACCEPTED, REJECTED, INCOMPLETE, AXIOMS_REFUSED, STATEMENT_MISMATCH, CHALLENGE_ERROR, BUDGET, UNDETERMINED, NONE];

    /// <summary>The executions of a <c>check</c> row.</summary>
    public static readonly IReadOnlyList<string> ROW_EXECUTIONS = [COMPLETED, TIMEOUT, MEMORY_CAP, CRASHED, CANCELLED, NONE];

    /// <summary>The paths of a <c>check</c> row.</summary>
    public static readonly IReadOnlyList<string> PATHS = [POOL, FRESH, NONE];

    /// <summary>The classes of a <c>check</c> row's first error.</summary>
    public static readonly IReadOnlyList<string> ERROR_KINDS = [UNKNOWN_IDENTIFIER, TYPE_MISMATCH, UNSOLVED_GOALS, TACTIC_FAILED, SYNTAX, OTHER];

    /// <summary>The verifications.</summary>
    public static readonly IReadOnlyList<string> VERIFICATIONS = [CHECK, CONFIRM, RECHECK, CHALLENGE_EXPORT, PROFILE, EXPORT_COMPILED, FAST, COMPARE, KERNEL];

    /// <summary>The sandboxes a copy ran in.</summary>
    public static readonly IReadOnlyList<string> SANDBOXES = [BWRAP, NONE];

    /// <summary>The faults of a node that could not work on a package.</summary>
    public static readonly IReadOnlyList<string> NODE_FAULTS =
    [
        VERSION_MISMATCH, PACKAGE_INVALID, TICKET_INVALID, PACKAGE_TOO_LARGE, PACKAGE_HASH_MISMATCH, PACKAGE_UNREADABLE, PACKAGE_MISMATCH, MEMORY_INSUFFICIENT,
        DISK_INSUFFICIENT, TOOLCHAIN_UNAVAILABLE, PROFILE_UNAVAILABLE, DOWNLOAD_FAILED, UPLOAD_FAILED
    ];

    /// <summary>Why a node runs as many Lean processes as it does.</summary>
    public static readonly IReadOnlyList<string> DEGREE_REASONS = [CORES, CAP, MEMORY, COMMIT, NO_MEMORY];

    #endregion
}
