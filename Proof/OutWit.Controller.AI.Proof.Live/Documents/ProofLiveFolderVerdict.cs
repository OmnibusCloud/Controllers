namespace OutWit.Controller.AI.Proof.Live.Documents;

/// <summary>What the check of a folder of documents came to.</summary>
internal sealed class ProofLiveFolderVerdict
{
    #region Constructors

    /// <summary>
    /// Makes a verdict.
    /// </summary>
    /// <param name="documents">The set of documents the folder was held to.</param>
    public ProofLiveFolderVerdict(IReadOnlyList<ProofLiveDocument> documents)
    {
        Documents = documents;
    }

    #endregion

    #region Properties

    /// <summary>The set of documents the folder was held to: a run's or a replay's.</summary>
    public IReadOnlyList<ProofLiveDocument> Documents { get; }

    /// <summary>Whether the set is a replay's.</summary>
    public bool IsReplay => Documents.Contains(ProofLiveDocuments.CERTIFICATE);

    /// <summary>The files of the set that are not in the folder.</summary>
    public List<string> Missing { get; } = [];

    /// <summary>The files that do not hold to their schemas.</summary>
    public List<string> Invalid { get; } = [];

    /// <summary>What the controller's validator found: the documents that do not agree with each other, each its rule and its detail.</summary>
    public List<string> Violations { get; } = [];

    /// <summary>The places where a document holds a machine's name, a node's id or a path.</summary>
    public List<string> Leaks { get; } = [];

    /// <summary>Whether every document is there, holds to its schema and agrees with the others.</summary>
    public bool Holds => Missing.Count == 0 && Invalid.Count == 0 && Violations.Count == 0;

    #endregion
}
