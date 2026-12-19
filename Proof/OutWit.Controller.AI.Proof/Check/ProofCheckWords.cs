namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// The words a row of a <c>check</c> run says its verdict, its execution, the class of its refused
/// axioms and of its first error with: the closed lists of the documents.
/// </summary>
internal static class ProofCheckWords
{
    #region Constants

    /// <summary>The verdict of a solution Lean accepted.</summary>
    public const string ACCEPTED = "accepted";

    /// <summary>The verdict of a solution Lean reported an error about.</summary>
    public const string REJECTED = "rejected";

    /// <summary>The verdict of a solution that rests on <c>sorryAx</c>.</summary>
    public const string INCOMPLETE = "incomplete";

    /// <summary>The verdict of a solution that rests on an axiom outside the permitted ones.</summary>
    public const string AXIOMS_REFUSED = "axioms_refused";

    /// <summary>The verdict of a solution whose theorem is not the challenge's.</summary>
    public const string STATEMENT_MISMATCH = "statement_mismatch";

    /// <summary>The verdict of an item whose challenge does not elaborate on the profile.</summary>
    public const string CHALLENGE_ERROR = "challenge_error";

    /// <summary>The verdict of a solution that reached its budget of heartbeats.</summary>
    public const string BUDGET = "budget";

    /// <summary>No verdict: the execution did not complete.</summary>
    public const string UNDETERMINED = "undetermined";

    /// <summary>The execution of a process that ended by itself.</summary>
    public const string COMPLETED = "completed";

    /// <summary>The execution of a process the wall-clock cap ended.</summary>
    public const string TIMEOUT = "timeout";

    /// <summary>The execution of a process the memory cap ended.</summary>
    public const string MEMORY_CAP = "memory_cap";

    /// <summary>The execution of a process that crashed, or ended in a way the controller does not classify.</summary>
    public const string CRASHED = "crashed";

    /// <summary>The execution of a process a cancel ended.</summary>
    public const string CANCELLED = "cancelled";

    /// <summary>No class, or a row that is not about this.</summary>
    public const string NONE = "none";

    /// <summary>The class of an axiom of a text or a library.</summary>
    public const string CUSTOM = "custom";

    /// <summary>The class of an axiom a native evaluation left.</summary>
    public const string NATIVE = "native";

    /// <summary>The class of an error about a name Lean does not know.</summary>
    public const string UNKNOWN_IDENTIFIER = "unknown_identifier";

    /// <summary>The class of an error about a term of another type.</summary>
    public const string TYPE_MISMATCH = "type_mismatch";

    /// <summary>The class of an error about goals left open.</summary>
    public const string UNSOLVED_GOALS = "unsolved_goals";

    /// <summary>The class of an error of a tactic that failed.</summary>
    public const string TACTIC_FAILED = "tactic_failed";

    /// <summary>The class of an error of Lean's parser.</summary>
    public const string SYNTAX = "syntax";

    /// <summary>The class of any other error.</summary>
    public const string OTHER = "other";

    #endregion

    #region Functions

    /// <summary>The word of a verdict.</summary>
    /// <param name="verdict">The verdict.</param>
    /// <returns>The word.</returns>
    public static string Of(ProofCheckVerdict verdict)
    {
        return verdict switch
        {
            ProofCheckVerdict.Accepted => ACCEPTED,
            ProofCheckVerdict.Rejected => REJECTED,
            ProofCheckVerdict.Incomplete => INCOMPLETE,
            ProofCheckVerdict.AxiomsRefused => AXIOMS_REFUSED,
            ProofCheckVerdict.StatementMismatch => STATEMENT_MISMATCH,
            ProofCheckVerdict.ChallengeError => CHALLENGE_ERROR,
            ProofCheckVerdict.Budget => BUDGET,
            _ => UNDETERMINED
        };
    }

    /// <summary>The word of an execution.</summary>
    /// <param name="execution">The execution.</param>
    /// <returns>The word.</returns>
    public static string Of(ProofCheckExecution execution)
    {
        return execution switch
        {
            ProofCheckExecution.Completed => COMPLETED,
            ProofCheckExecution.Timeout => TIMEOUT,
            ProofCheckExecution.MemoryCap => MEMORY_CAP,
            ProofCheckExecution.Cancelled => CANCELLED,
            _ => CRASHED
        };
    }

    /// <summary>The word of the class of refused axioms.</summary>
    /// <param name="axioms">The class.</param>
    /// <returns>The word.</returns>
    public static string Of(ProofCheckAxiomClass axioms)
    {
        return axioms switch
        {
            ProofCheckAxiomClass.Custom => CUSTOM,
            ProofCheckAxiomClass.Native => NATIVE,
            _ => NONE
        };
    }

    /// <summary>The word of the class of an error.</summary>
    /// <param name="error">The class.</param>
    /// <returns>The word.</returns>
    public static string Of(ProofCheckErrorKind error)
    {
        return error switch
        {
            ProofCheckErrorKind.UnknownIdentifier => UNKNOWN_IDENTIFIER,
            ProofCheckErrorKind.TypeMismatch => TYPE_MISMATCH,
            ProofCheckErrorKind.UnsolvedGoals => UNSOLVED_GOALS,
            ProofCheckErrorKind.TacticFailed => TACTIC_FAILED,
            ProofCheckErrorKind.Syntax => SYNTAX,
            ProofCheckErrorKind.Other => OTHER,
            _ => NONE
        };
    }

    #endregion
}
