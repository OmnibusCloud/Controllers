namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// What one item's run through Lean came to: the verdict and the execution, the class of the
/// refused axioms and of the first error, the first error itself (cut to a bound) and how many
/// followed, what the report said, and what the process cost. A plain internal type: no row, no
/// wire type, no document is made of it here.
/// </summary>
internal sealed class ProofCheckResult
{
    #region Properties

    /// <summary>The verdict; <see cref="ProofCheckVerdict.Undetermined"/> unless the execution completed.</summary>
    public required ProofCheckVerdict Verdict { get; init; }

    /// <summary>How the process ended.</summary>
    public required ProofCheckExecution Execution { get; init; }

    /// <summary>Why there is no verdict, when the process ended by itself, could not run, or did not import the profile within the import's cap.</summary>
    public ProofCheckCause Cause { get; init; }

    /// <summary>The class of the refused axioms, for <see cref="ProofCheckVerdict.AxiomsRefused"/>.</summary>
    public ProofCheckAxiomClass AxiomClass { get; init; }

    /// <summary>The class of the first error that decided the verdict.</summary>
    public ProofCheckErrorKind ErrorKind { get; init; }

    /// <summary>The first error that decided the verdict, cut to a bound; empty when none.</summary>
    public string FirstError { get; init; } = "";

    /// <summary>The line of the item's text the first error stands on (the first line is 1); 0 when none.</summary>
    public int FirstErrorLine { get; init; }

    /// <summary>The column the first error stands at (the first column is 0).</summary>
    public int FirstErrorColumn { get; init; }

    /// <summary>The errors about the solution.</summary>
    public int SolutionErrors { get; init; }

    /// <summary>The errors about the challenge and the item's opened namespaces.</summary>
    public int ChallengeErrors { get; init; }

    /// <summary>The axioms the solution rests on, as the report named them; empty without a report.</summary>
    public IReadOnlyList<string> Axioms { get; init; } = [];

    /// <summary>The axioms outside the permitted ones.</summary>
    public IReadOnlyList<string> RefusedAxioms { get; init; } = [];

    /// <summary>The heartbeats the solution's command took; null when not measured.</summary>
    public long? SolutionHeartbeats { get; init; }

    /// <summary>The heartbeats the challenge's command took; null when not measured.</summary>
    public long? ChallengeHeartbeats { get; init; }

    /// <summary>The hash of the solution's type; null without a report.</summary>
    public ulong? TypeHash { get; init; }

    /// <summary>The hash of the solution's value; null without a report.</summary>
    public ulong? ValueHash { get; init; }

    /// <summary>Lean's version as the report states it; empty without a report.</summary>
    public string Lean { get; init; } = "";

    /// <summary>The solution's constant by its full name, as the report states it; empty without a report.</summary>
    public string Name { get; init; } = "";

    /// <summary>The wall-clock seconds of the process.</summary>
    public double Seconds { get; init; }

    /// <summary>The peak memory of the process tree, in bytes.</summary>
    public long PeakMemory { get; init; }

    /// <summary>The exit code of the process, when it ended by itself.</summary>
    public int? ExitCode { get; init; }

    /// <summary>The signal the process died by (Linux, macOS).</summary>
    public int? Signal { get; init; }

    #endregion
}
