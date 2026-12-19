using System.Text.Json;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Live.Documents;

/// <summary>
/// Holds the four documents of a run or of a replay, as they lie in a folder, to everything the
/// tool can hold them to without the server: each to its schema, the four to each other by the
/// controller's own validator (<see cref="ProofDocumentsValidator"/>), and every value of each to
/// the rule that no machine, node or folder of a machine is named (<see cref="ProofLiveLeaks"/>).
/// What it finds is printed loudly, a line a finding, and never the value that was found.
/// </summary>
internal sealed class ProofLiveFolderCheck
{
    #region Constants

    /// <summary>The most violations of the validator printed.</summary>
    public const int SHOWN_VIOLATIONS = 20;

    #endregion

    #region Fields

    private readonly TextWriter m_output;
    private readonly ProofLiveLeaks m_leaks;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the check.
    /// </summary>
    /// <param name="output">Where the lines go.</param>
    /// <param name="leaks">The rule of what no document may name.</param>
    public ProofLiveFolderCheck(TextWriter output, ProofLiveLeaks leaks)
    {
        m_output = output;
        m_leaks = leaks;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Holds a folder's documents.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="documents">The set it holds: <see cref="ProofLiveDocuments.RUN"/> or <see cref="ProofLiveDocuments.REPLAY"/>.</param>
    /// <returns>What it came to.</returns>
    public ProofLiveFolderVerdict Check(string folder, IReadOnlyList<ProofLiveDocument> documents)
    {
        var verdict = new ProofLiveFolderVerdict(documents);
        foreach (var document in documents)
        {
            var path = Path.Combine(folder, document.File);
            if (!File.Exists(path))
            {
                verdict.Missing.Add(document.File);
                m_output.WriteLine($"{ProofLiveGuard.LOUD}{document.File,-16} IS NOT THERE");
                continue;
            }

            var schema = ProofLiveDocuments.SchemaOf(document);
            var held = ProofLiveDocumentCheck.CheckFile(path, schema, document.Lines);
            var size = document.Lines ? $"{held.Items} row(s), {held.Bytes} bytes" : $"{held.Bytes} bytes";
            m_output.WriteLine(held.IsValid
                ? $"  {document.File,-16} {size}: valid ({schema.Name})"
                : $"{ProofLiveGuard.LOUD}{document.File,-16} {size}: DOES NOT HOLD TO {schema.Name} ({held.Faulty} faulty)");
            foreach (var error in held.Errors)
                m_output.WriteLine($"{ProofLiveGuard.LOUD}  {error}");

            if (!held.IsValid)
                verdict.Invalid.Add(document.File);

            verdict.Leaks.AddRange(m_leaks.FindInFile(path, document.Lines));
        }

        if (verdict.Missing.Count == 0)
            Validate(folder, verdict);

        foreach (var leak in verdict.Leaks)
            m_output.WriteLine($"{ProofLiveGuard.LOUD}LEAK: {leak}");

        return verdict;
    }

    #endregion

    #region Tools

    /// <summary>Holds the four documents to each other by the controller's validator.</summary>
    private void Validate(string folder, ProofLiveFolderVerdict verdict)
    {
        var report = ProofLiveJson.Read(Path.Combine(folder, ProofLiveDocuments.REPORT.File));
        var integrity = ProofLiveJson.Read(Path.Combine(folder, ProofLiveDocuments.INTEGRITY.File));
        var provenance = ProofLiveJson.Read(Path.Combine(folder, ProofLiveDocuments.PROVENANCE.File));
        IReadOnlyList<ProofViolationData> violations;
        try
        {
            if (report is not { } r || integrity is not { } i || provenance is not { } p)
            {
                Violation(verdict, ProofDocumentsValidator.UNREADABLE, "a document is not one JSON value");
                return;
            }

            if (verdict.IsReplay)
            {
                if (ProofLiveJson.Read(Path.Combine(folder, ProofLiveDocuments.CERTIFICATE.File)) is not { } certificate)
                {
                    Violation(verdict, ProofDocumentsValidator.UNREADABLE, "the certificate is not one JSON value");
                    return;
                }

                violations = ProofDocumentsValidator.ReplayRun(certificate, r, i, p);
            }
            else
            {
                violations = ProofDocumentsValidator.CheckRun(ProofLiveJson.Rows(Path.Combine(folder, ProofLiveDocuments.RESULTS.File)), r, i, p);
            }
        }
        catch (JsonException)
        {
            Violation(verdict, ProofDocumentsValidator.UNREADABLE, "a row of the results is not one JSON value");
            return;
        }

        if (violations.Count == 0)
        {
            m_output.WriteLine($"  {"together",-16} the documents agree with each other (the controller's validator)");
            return;
        }

        m_output.WriteLine($"{ProofLiveGuard.LOUD}{"together",-16} THE DOCUMENTS DO NOT AGREE: {violations.Count} violation(s) of the controller's validator");
        foreach (var violation in violations)
            Violation(verdict, violation.Rule, violation.Detail);
    }

    private void Violation(ProofLiveFolderVerdict verdict, string rule, string detail)
    {
        verdict.Violations.Add($"{rule}: {detail}");
        if (verdict.Violations.Count <= SHOWN_VIOLATIONS)
            m_output.WriteLine($"{ProofLiveGuard.LOUD}  {rule}: {detail}");
    }

    #endregion
}
