namespace OutWit.Controller.AI.Proof.Live.Documents;

/// <summary>
/// The documents of the controller's scripts and where their schemas are: in <c>docs/</c> beside
/// the tool, copied there from the controller's own <c>docs/</c> when the tool is built.
/// </summary>
internal static class ProofLiveDocuments
{
    #region Constants

    /// <summary>The folder beside the tool that holds the schemas.</summary>
    public const string DOCS_FOLDER = "docs";

    /// <summary>The results of <c>ProofRun</c>: one row an item of the set.</summary>
    public static readonly ProofLiveDocument RESULTS = new("results", "results.jsonl", "proof-results.schema.json", true);

    /// <summary>The certificate of <c>ProofReplay</c>.</summary>
    public static readonly ProofLiveDocument CERTIFICATE = new("certificate", "certificate.json", "proof-certificate.schema.json", false);

    /// <summary>The report of a run or a replay.</summary>
    public static readonly ProofLiveDocument REPORT = new("report", "report.json", "proof-report.schema.json", false);

    /// <summary>The integrity document of a run or a replay.</summary>
    public static readonly ProofLiveDocument INTEGRITY = new("integrity", "integrity.json", "proof-integrity.schema.json", false);

    /// <summary>The provenance of a run or a replay.</summary>
    public static readonly ProofLiveDocument PROVENANCE = new("provenance", "provenance.json", "proof-provenance.schema.json", false);

    /// <summary>The capabilities document of <c>ProofRuntimeDiagnostics</c>.</summary>
    public static readonly ProofLiveDocument CAPABILITIES = new("capabilities", "capabilities.json", "proof-capabilities.schema.json", false);

    /// <summary>The four documents of a run, in the order they are downloaded.</summary>
    public static readonly IReadOnlyList<ProofLiveDocument> RUN = [RESULTS, REPORT, INTEGRITY, PROVENANCE];

    /// <summary>The four documents of a replay, in the order they are downloaded.</summary>
    public static readonly IReadOnlyList<ProofLiveDocument> REPLAY = [CERTIFICATE, REPORT, INTEGRITY, PROVENANCE];

    #endregion

    #region Functions

    /// <summary>
    /// Loads the schema of a document from beside the tool.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>Its schema.</returns>
    /// <exception cref="FileNotFoundException">The schema is not beside the tool.</exception>
    /// <exception cref="InvalidDataException">The schema uses a keyword the tool does not check.</exception>
    public static ProofLiveSchema SchemaOf(ProofLiveDocument document)
    {
        var path = Path.Combine(AppContext.BaseDirectory, DOCS_FOLDER, document.Schema);
        if (!File.Exists(path))
            throw new FileNotFoundException($"the schema {document.Schema} is not beside the tool (expected in {DOCS_FOLDER}/)");

        return ProofLiveSchema.Load(path);
    }

    /// <summary>
    /// The documents a folder holds the set of: a run's when it holds its results, a replay's when
    /// it holds its certificate.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The documents; null when the folder holds neither.</returns>
    public static IReadOnlyList<ProofLiveDocument>? Of(string folder)
    {
        if (File.Exists(Path.Combine(folder, RESULTS.File)))
            return RUN;

        return File.Exists(Path.Combine(folder, CERTIFICATE.File)) ? REPLAY : null;
    }

    #endregion
}
