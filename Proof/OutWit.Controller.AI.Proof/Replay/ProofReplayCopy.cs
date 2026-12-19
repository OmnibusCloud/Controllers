using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What one copy of a verification returns (<see cref="ProofVerificationResultData"/>), in its three
/// shapes, each member null where the documents say it is when its step did not run:
/// <list type="bullet">
/// <item>the node did not work on the package (a node fault): the code and its fixed words, and
/// nothing else; the work goes elsewhere;</item>
/// <item>the input was refused before any program started (a pre-check code, or an export that is not
/// the package's): the copy completed its work and its answer is the refusal; no ending, no time, no
/// peak, no caps, since no program ran;</item>
/// <item>the program ran: its execution and outcome as its table classifies them, its ending (only when
/// it ended by itself or by a signal: a cap or a cancel of ours is no ending of the program's) with the
/// message normalised and cut to 1,024 characters, its seconds, the tree's peak as the platform
/// measures it, the caps it ran under and the sandbox word.</item>
/// </list>
/// Nothing in it names the machine or its platform. The axioms the main theorems use are not stated:
/// the comparator does not write them.
/// </summary>
internal static class ProofReplayCopy
{
    #region Functions

    /// <summary>A package the node did not work on.</summary>
    /// <param name="verification">The activity's verification.</param>
    /// <param name="ticket">The package's ticket, as it named it.</param>
    /// <param name="refused">Why.</param>
    /// <returns>The result.</returns>
    public static ProofVerificationResultData Fault(string verification, string ticket, ProofPackageException refused)
    {
        ArgumentNullException.ThrowIfNull(refused);

        return new ProofVerificationResultData
        {
            Verification = verification,
            Ticket = ProofTickets.IsWellFormed(ticket) ? ticket : "",
            FaultCode = refused.Code,
            FaultMessage = ProofCheckMessages.Cut(refused.Message),
            Execution = ProofResultWords.UNAVAILABLE,
            Outcome = ProofResultWords.UNDETERMINED,
            Sandbox = ProofResultWords.NONE
        };
    }

    /// <summary>An export refused before any program started: by the pre-check, or as not the package's.</summary>
    /// <param name="package">The package.</param>
    /// <param name="precheck">The pre-check's verdict.</param>
    /// <param name="refusal">The refusal of the export's identity; empty for a pre-check's code.</param>
    /// <returns>The result.</returns>
    public static ProofVerificationResultData Refused(ProofVerificationPackageData package, ProofExportCheckData precheck, string refusal)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(precheck);

        return new ProofVerificationResultData
        {
            Verification = package.Verification,
            Ticket = package.Ticket,
            Precheck = precheck,
            ExportSha256 = Digest(precheck.Sha256),
            Refusal = refusal,
            Execution = ProofResultWords.COMPLETED,
            Outcome = ProofResultWords.UNDETERMINED,
            Sandbox = ProofResultWords.NONE
        };
    }

    /// <summary>A copy whose program ran, or could not start.</summary>
    /// <param name="package">The package.</param>
    /// <param name="precheck">The pre-check's verdict: accepted.</param>
    /// <param name="challengeSha256">The challenge's export's SHA-256 as read (<c>compare</c>); null otherwise.</param>
    /// <param name="run">How the program ran.</param>
    /// <param name="roots">The folders a message is normalised by.</param>
    /// <returns>The result.</returns>
    public static ProofVerificationResultData Ran(ProofVerificationPackageData package, ProofExportCheckData precheck, string? challengeSha256, ProofReplayRun run, ProofCheckRoots roots)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(precheck);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(roots);

        var process = run.Process;
        var started = process.Ending != ProofProcessEnding.NotStarted;
        var ended = process.Ending is ProofProcessEnding.Exited or ProofProcessEnding.Signaled;
        return new ProofVerificationResultData
        {
            Verification = package.Verification,
            Ticket = package.Ticket,
            Precheck = precheck,
            ExportSha256 = Digest(precheck.Sha256),
            ChallengeExportSha256 = challengeSha256,
            Ending = ended
                ? new ProofEndingData { ExitCode = process.Signal == null ? process.ExitCode : null, Signal = process.Signal, Message = ProofCheckMessages.Normalise(run.Message, roots) }
                : null,
            Execution = run.Execution,
            Outcome = run.Outcome,
            Seconds = started ? Math.Round(process.Seconds, 3) : null,
            PeakBytes = started && process.PeakMemory > 0 ? process.PeakMemory : null,
            Caps = started ? package.Caps.Clone() : null,
            Sandbox = started ? run.Sandbox : ProofResultWords.NONE
        };
    }

    #endregion

    #region Tools

    private static string? Digest(string sha256)
    {
        return sha256.Length > 0 ? sha256 : null;
    }

    #endregion
}
