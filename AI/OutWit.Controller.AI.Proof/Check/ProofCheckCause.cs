namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// Why an item has no verdict although its process ended by itself, or could not run: what the
/// diagnostics say beside <see cref="ProofCheckExecution.Crashed"/>, and beside
/// <see cref="ProofCheckExecution.Timeout"/> when the cap that passed was not the item's.
/// </summary>
internal enum ProofCheckCause
{
    /// <summary>Nothing: the item has a verdict, or a cap or a cancel ended it.</summary>
    None,

    /// <summary>Lean could not be started.</summary>
    NotStarted,

    /// <summary>Lean was not started: the machine can never hold a Lean process of the profile (<see cref="Degree.ProofDegreeAdmission"/>).</summary>
    NotAdmitted,

    /// <summary>Lean died by a signal (Linux, macOS).</summary>
    Signal,

    /// <summary>Lean ended with an exit code it does not give for a text (0 or 1), among them an exception code on Windows; or its code does not fit its errors (1 when, and only when, there is one).</summary>
    ExitUnexpected,

    /// <summary>A line of Lean's output could not be read: it opened a JSON object and was no message, or it was past a bound.</summary>
    OutputUnreadable,

    /// <summary>The profile's modules or the controller's own did not load, or their import did not end within its own cap.</summary>
    ProfileNotLoaded,

    /// <summary>The report did not come, and nothing else Lean said tells the verdict.</summary>
    ReportMissing,

    /// <summary>A message stood at the report's place and was no report of this run (another form, another nonce).</summary>
    ReportInvalid,

    /// <summary>More than one message stood at the report's place.</summary>
    ReportDuplicated
}
