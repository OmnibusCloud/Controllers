using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Confirm;

/// <summary>
/// What one confirmation came to, in the words of the documents: the comparator's outcome
/// (<c>accepted</c>, <c>statement_mismatch</c>, <c>axioms_refused</c>, <c>kernel_rejected</c>, or
/// <c>undetermined</c>) and how it ended (<c>completed</c>, <c>unsupported</c>, <c>timeout</c>,
/// <c>memory_cap</c>, <c>crashed</c>, <c>cancelled</c>); or the refusal of its input before the
/// comparator ran (an export that is not the bytes its record states, an export the pre-check
/// refuses, a pair that is not of one challenge and one policy, a machine that cannot hold it),
/// which is no answer, never a verdict. With it: the comparator's message as kept, the input
/// digests as read, and what the run cost. A plain internal type: no row, no wire type, no document
/// is made of it here.
/// </summary>
internal sealed class ProofConfirmResult
{
    #region Properties

    /// <summary>The confirmation key (<see cref="ProofConfirmRequest.Key"/>).</summary>
    public required string Key { get; init; }

    /// <summary>The comparator's outcome: a word of the documents' outcomes; <c>undetermined</c> when it did not complete or did not run.</summary>
    public required string Outcome { get; init; }

    /// <summary>How the comparator ended: a word of the documents' executions; <c>none</c> when it did not run.</summary>
    public required string Execution { get; init; }

    /// <summary>The code of the input's refusal (a pre-check code, a mismatch of a record, a node's fault); empty when the input was taken.</summary>
    public string Refusal { get; init; } = "";

    /// <summary>Why the input was refused, or what the comparator said last, normalised (no folder of the machine) and cut to a bound; empty when nothing.</summary>
    public string Message { get; init; } = "";

    /// <summary>The comparator's exit code; null when it did not end by itself.</summary>
    public int? ExitCode { get; init; }

    /// <summary>The signal it died by; null when none.</summary>
    public int? Signal { get; init; }

    /// <summary>The SHA-256 of the candidate's export as read here; empty when it was not read whole.</summary>
    public string SolutionSha256 { get; init; } = "";

    /// <summary>The SHA-256 of the challenge's export as read here; empty when it was not read whole.</summary>
    public string ChallengeSha256 { get; init; } = "";

    /// <summary>The comparator's wall-clock seconds.</summary>
    public double Seconds { get; init; }

    /// <summary>The peak memory of the comparator's process tree, in bytes.</summary>
    public long PeakMemory { get; init; }

    /// <summary>
    /// The confirmation's result for its row, as one copy gives it: <c>confirmed</c> when the
    /// comparator accepted, <c>refused</c> when it refused with a reason of its own, empty when there
    /// is no answer (it did not complete, or the input was refused).
    /// </summary>
    public string Result => Execution != ProofResultWords.COMPLETED ? ""
        : Outcome == ProofResultWords.ACCEPTED ? ProofRunWords.CONFIRMED
        : ProofRunWords.REFUSED;

    /// <summary>For <c>refused</c>, the comparator's reason (<c>statement_mismatch</c>, <c>axioms_refused</c>, <c>kernel_rejected</c>); otherwise empty.</summary>
    public string Code => Result == ProofRunWords.REFUSED ? Outcome : "";

    #endregion
}
