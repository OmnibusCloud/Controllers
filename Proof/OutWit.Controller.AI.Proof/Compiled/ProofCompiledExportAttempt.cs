using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// One run of the revision's exporter on a project's compiled files (<see cref="ProofCompiledExport"/>): how it ended, and
/// the file it wrote when it ended well.
/// </summary>
internal sealed class ProofCompiledExportAttempt
{
    #region Properties

    /// <summary>The execution: <c>completed</c> for an export or a refusal of the files.</summary>
    public required string Execution { get; init; }

    /// <summary>The refusal of the files, or empty.</summary>
    public string Refusal { get; init; } = "";

    /// <summary>Why there is no export, as the program said it; empty when there is one.</summary>
    public string Message { get; init; } = "";

    /// <summary>The seconds the exporter ran; 0 when it was not started.</summary>
    public double Seconds { get; init; }

    /// <summary>The peak of its tree, in bytes.</summary>
    public long PeakMemory { get; init; }

    /// <summary>The sandbox it ran in.</summary>
    public string Sandbox { get; init; } = ProofResultWords.NONE;

    /// <summary>The export's bytes.</summary>
    public long Bytes { get; init; }

    /// <summary>The SHA-256 of the bytes the exporter wrote.</summary>
    public string Sha256 { get; init; } = "";

    /// <summary>Whether the machine ended it: a signal, an exit of the system's own, a file of the library it could not read.</summary>
    public bool EndedByMachine { get; init; }

    /// <summary>Whether the file is there whole.</summary>
    public bool IsExported => Execution == ProofResultWords.COMPLETED && Refusal.Length == 0;

    #endregion
}
