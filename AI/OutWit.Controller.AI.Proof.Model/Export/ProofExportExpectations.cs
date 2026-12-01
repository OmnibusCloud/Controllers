namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// What whoever submitted an export states about it, which the pre-check holds the export to:
/// the Lean build its meta line must name, the theorems it must declare, and its sizes. None of
/// it is trusted: a statement the export does not keep is a refusal, and the sizes decide only
/// how much memory the pre-check takes and where it stops reading.
/// </summary>
public sealed class ProofExportExpectations
{
    #region Properties

    /// <summary>The Lean version the meta line must name (for example <c>4.36.0</c>); null: the line's version is not held to anything.</summary>
    public string? Lean { get; init; }

    /// <summary>The git hash of the Lean build the meta line must name, as the line writes it; null: not held to anything.</summary>
    public string? LeanGithash { get; init; }

    /// <summary>
    /// The theorems the export must declare as theorems, each by its full name with a dot between
    /// its parts (<c>Marton.pfr_conjecture</c>). At most <see cref="ProofExportLimits.THEOREMS"/>
    /// names, of at most <see cref="ProofExportLimits.THEOREM_NAME_BYTES"/> bytes each and of at
    /// most <see cref="ProofExportLimits.THEOREM_PARTS"/> parts together (a start that several
    /// names share counted once), each of them well-formed text (no half of a surrogate pair). A
    /// list past one of these limits is refused as a missing theorem, since nothing can be found
    /// for it, and the reason names the limit.
    /// </summary>
    public IReadOnlyList<string> Theorems { get; init; } = [];

    /// <summary>
    /// The size of the export, decompressed, in bytes; 0: not stated. The table of the
    /// repeated-entry rule is sized from it, and made when the first entry is read. An export
    /// larger than stated may fill the table, and then the rule is left out and the verdict says so.
    /// </summary>
    public long Bytes { get; init; }

    /// <summary>The size of the export's compressed form in bytes; 0: not stated. A compressed form with more bytes is refused as too large.</summary>
    public long BlobBytes { get; init; }

    #endregion
}
