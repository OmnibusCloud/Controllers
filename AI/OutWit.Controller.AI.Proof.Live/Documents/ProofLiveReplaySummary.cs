using System.Text.Json;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Model;
using static OutWit.Controller.AI.Proof.Live.Documents.ProofLiveJson;

namespace OutWit.Controller.AI.Proof.Live.Documents;

/// <summary>
/// The summary of a <c>replay</c>, from its certificate and its integrity document: the three
/// outcomes kept apart (the mathematical one, the execution, the assurance with its reasons), the
/// refusal, the five dimensions, the stages and each verification of the full stage, the
/// certificate's sentences, the copies of each step and the alarms. An alarm of the integrity
/// document, and a certificate whose assurance is <c>disputed</c>, make the replay alarming.
/// </summary>
internal sealed class ProofLiveReplaySummary
{
    #region Fields

    private readonly TextWriter m_output;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the summary.
    /// </summary>
    /// <param name="output">Where the lines go.</param>
    public ProofLiveReplaySummary(TextWriter output)
    {
        m_output = output;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Prints the summary of the replay whose documents lie in a folder.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>What makes the replay alarming, one short phrase each; none when nothing does.</returns>
    public IReadOnlyList<string> Print(string folder)
    {
        var certificate = Read(Path.Combine(folder, ProofLiveDocuments.CERTIFICATE.File)) ?? default;
        var integrity = Read(Path.Combine(folder, ProofLiveDocuments.INTEGRITY.File)) ?? default;
        var dimensions = At(certificate, "dimensions");

        Line("outcome", Text(certificate, "outcome"));
        Line("execution", Text(certificate, "execution"));
        var reasons = Strings(certificate, "assurance_reasons");
        Line("assurance", Text(certificate, "assurance") + (reasons.Count > 0 ? $" ({string.Join(", ", reasons)})" : ""));
        Line("refusal", At(certificate, "refusal").ValueKind == JsonValueKind.Object ? $"{Text(certificate, "refusal", "code")} ({Text(certificate, "refusal", "where")})" : "none");
        Line("statement", $"{Text(dimensions, "statement_integrity", "result")}, by {Text(dimensions, "statement_integrity", "matcher")} {Text(dimensions, "statement_integrity", "matcher_version")}");
        Line("axioms", $"{Text(dimensions, "axiom_integrity", "result")}: {string.Join(" ", Strings(dimensions, "axiom_integrity", "used"))}");
        Line("kernels", $"{Text(dimensions, "kernel_verification", "result")}: {Kernels(dimensions)}");
        Line("machines", $"{Text(dimensions, "execution_integrity", "result")}, binding {Text(dimensions, "execution_integrity", "binding")}, " +
                         $"disputes {Text(dimensions, "execution_integrity", "disputes")}, lies {Text(dimensions, "execution_integrity", "lies")}");
        Line("source", $"{Text(dimensions, "source_provenance", "result")}: {Text(dimensions, "source_provenance", "project", "name")} at {Text(dimensions, "source_provenance", "project", "commit")}");
        Line("stages", $"fast {Text(certificate, "stages", "fast", "state")} {Text(certificate, "stages", "fast", "outcome")}, full {Text(certificate, "stages", "full", "state")} {Text(certificate, "stages", "full", "outcome")}");
        foreach (var verification in Items(certificate, "stages", "full", "verifications"))
        {
            Line("", $"{Text(verification, "verification")} ({Text(verification, "program")} {Text(verification, "version")}): {Text(verification, "outcome")}, " +
                     $"{Text(verification, "execution")}, {Text(verification, "copies_completed")} of {Text(verification, "copies_asked")} copies, {Text(verification, "machines_agreed")} machine(s) agreed");
        }

        foreach (var step in Items(integrity, "replay", "verifications"))
        {
            Line("copies", $"{Text(step, "verification")}: {Text(step, "copies_completed")} of {Text(step, "copies_asked")} completed, {Text(step, "machines_agreed")} agreed, " +
                           $"settled by {Text(step, "settled_by")}");
        }

        foreach (var message in Strings(certificate, "messages"))
            Line("says", message);

        var alarms = new List<string>(Strings(integrity, "alarms"));
        if (Text(certificate, "assurance") == ProofRunWords.DISPUTED && !alarms.Contains(ProofRunWords.DISPUTED))
            alarms.Add(ProofRunWords.DISPUTED);

        Line("alarms", alarms.Count == 0 ? "none" : string.Join(", ", alarms), alarms.Count > 0);
        return alarms;
    }

    #endregion

    #region Tools

    private static string Kernels(JsonElement dimensions)
    {
        var kernels = Items(dimensions, "kernel_verification", "kernels")
            .Select(kernel => $"{Text(kernel, "name")} {Text(kernel, "version")} ({Text(kernel, "verification")}) {Text(kernel, "outcome")} on {Text(kernel, "machines_agreed")}")
            .ToList();
        return kernels.Count == 0 ? "-" : string.Join("; ", kernels);
    }

    private static IEnumerable<JsonElement> Items(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        return value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];
    }

    private void Line(string label, string text, bool loud = false)
    {
        var prefix = loud ? ProofLiveGuard.LOUD : "  ";
        m_output.WriteLine(label.Length == 0 ? $"{prefix}{"",-10}  {text}" : $"{prefix}{label,-10}: {text}");
    }

    #endregion
}
