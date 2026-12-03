namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>One result that was taken: its rows as they lie in the spool, and what the run's ledger counts of it.</summary>
internal sealed class ProofIntakeAnswer
{
    #region Properties

    /// <summary>Its rows, one an entry of the package.</summary>
    public List<ProofIntakeRow> Rows { get; } = [];

    /// <summary>The indices of the rows whose program came to its end.</summary>
    public List<int> Answered { get; } = [];

    /// <summary>The rows whose program did not, by how it ended.</summary>
    public Dictionary<string, int> Failures { get; } = new(StringComparer.Ordinal);

    /// <summary>The bytes of the result.</summary>
    public long Bytes { get; set; }

    /// <summary>The bytes of the exports its rows name.</summary>
    public long ExportedBytes { get; set; }

    #endregion
}
