using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Challenge;

/// <summary>
/// What a challenge's elaboration alone and its export under one axiom policy came to: whether it
/// elaborated on the profile (else it is a <c>challenge_error</c> for every item of its key), how
/// the elaboration's process ended, Lean's first error normalised, and the export with its digest. A plain internal
/// type: no wire type is made of it here.
/// </summary>
internal sealed class ProofChallengeResult
{
    #region Properties

    /// <summary>The challenge's key (<see cref="ProofChallengeExport.Key"/>).</summary>
    public required string Key { get; init; }

    /// <summary>The key of the export: the challenge key and the axiom policy it carries (<see cref="ProofChallengeRequest.ExportKey"/>).</summary>
    public required string ExportKey { get; init; }

    /// <summary>
    /// <see cref="ProofCheckVerdict.Accepted"/> when the challenge elaborated without an error
    /// (whatever its export came to), <see cref="ProofCheckVerdict.ChallengeError"/> when it gave
    /// one, <see cref="ProofCheckVerdict.Undetermined"/> when the elaboration did not complete.
    /// </summary>
    public required ProofCheckVerdict Verdict { get; init; }

    /// <summary>How the elaboration's process ended.</summary>
    public required ProofCheckExecution Execution { get; init; }

    /// <summary>Why there is no verdict, when the process ended by itself or could not run.</summary>
    public ProofCheckCause Cause { get; init; }

    /// <summary>Lean's first error, normalised and cut to a bound; empty when none.</summary>
    public string FirstError { get; init; } = "";

    /// <summary>The errors Lean gave.</summary>
    public int Errors { get; init; }

    /// <summary>The elaboration's wall-clock seconds, the import of the profile among them.</summary>
    public double Seconds { get; init; }

    /// <summary>The export; null when the challenge did not elaborate.</summary>
    public ProofLeanExportResult? Export { get; init; }

    #endregion
}
