namespace OutWit.Controller.AI.Proof.Confirm;

/// <summary>
/// An export a confirmation reads, and what its record says of it: the file on this machine, the
/// SHA-256 and the size its row (a candidate's export) or its maker (a challenge's export) stated.
/// The file is held to both before the comparator reads it.
/// </summary>
internal sealed class ProofConfirmExport
{
    #region Properties

    /// <summary>The export's file.</summary>
    public required string Path { get; init; }

    /// <summary>The SHA-256 its record states, 64 lower-case hexadecimal digits.</summary>
    public required string Sha256 { get; init; }

    /// <summary>The size its record states, in bytes.</summary>
    public required long Bytes { get; init; }

    #endregion
}
