namespace OutWit.Controller.AI.Proof.Ledger;

/// <summary>The documents of a <c>check</c> run, by the words <c>Proof.Collect</c> takes.</summary>
internal static class ProofRunDocuments
{
    #region Constants

    /// <summary>One line an item of the set.</summary>
    public const string RESULTS = "results";

    /// <summary>The rows counted.</summary>
    public const string REPORT = "report";

    /// <summary>What was asked, what came back and how it was settled.</summary>
    public const string INTEGRITY = "integrity";

    /// <summary>What the run ran with.</summary>
    public const string PROVENANCE = "provenance";

    /// <summary>The documents, in the order they are written.</summary>
    public static readonly IReadOnlyList<string> ALL = [RESULTS, REPORT, INTEGRITY, PROVENANCE];

    #endregion
}
