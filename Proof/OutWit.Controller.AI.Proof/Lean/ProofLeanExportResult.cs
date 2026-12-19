using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// What an export by the toolchain's exporter came to: the export's file, its SHA-256 and size,
/// the structural pre-check's verdict on it, and what the exporter cost; or why there is none. A
/// plain internal type: no row, no wire type, no document is made of it here.
/// </summary>
internal sealed class ProofLeanExportResult
{
    #region Properties

    /// <summary>What the export came to.</summary>
    public required ProofLeanExportOutcome Outcome { get; init; }

    /// <summary>
    /// Why there is no export, in words, normalised as a message of Lean's (no folder of the
    /// machine in it) and cut to a bound; empty when there is one.
    /// </summary>
    public string Reason { get; init; } = "";

    /// <summary>The export's file; empty when none was written.</summary>
    public string Path { get; init; } = "";

    /// <summary>The SHA-256 of the export's bytes, in lower-case hex; empty when none was written whole.</summary>
    public string Sha256 { get; init; } = "";

    /// <summary>The export's size, in bytes.</summary>
    public long Bytes { get; init; }

    /// <summary>The pre-check's verdict on the export; null when the export was not written whole.</summary>
    public ProofExportCheckData? Precheck { get; init; }

    /// <summary>The exporter's wall-clock seconds, its import of the module and the profile among them.</summary>
    public double Seconds { get; init; }

    /// <summary>The peak memory of the exporter's process tree, in bytes.</summary>
    public long PeakMemory { get; init; }

    /// <summary>
    /// The run of the item that wrote the module, when it was made for the export (an item that a
    /// pooled process had answered, run again fresh); null when the module came with the item's
    /// own run.
    /// </summary>
    public ProofCheckResult? Check { get; init; }

    /// <summary>Whether there is an export, and the pre-check accepted it.</summary>
    public bool IsExported => Outcome == ProofLeanExportOutcome.Exported;

    #endregion
}

/// <summary>
/// What an export came to.
/// </summary>
internal enum ProofLeanExportOutcome
{
    /// <summary>Exported, and the pre-check accepted the export.</summary>
    Exported,

    /// <summary>
    /// Exported, and the pre-check refused the export: a defect of the controller's or of the
    /// toolchain's, never a verdict on the item.
    /// </summary>
    Refused,

    /// <summary>
    /// No export: the module was not there or not the item's accepted one, the exporter could not
    /// start, ended otherwise than with 0, passed a cap, wrote more than the bound, or its file
    /// could not be written.
    /// </summary>
    Failed,

    /// <summary>No export: the run was cancelled.</summary>
    Cancelled
}
