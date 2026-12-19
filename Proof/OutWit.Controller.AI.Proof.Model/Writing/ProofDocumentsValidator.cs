using System.Text.Json;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofJsonRead;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// Holds the documents of one run to what a JSON Schema cannot say: that they agree with each other.
/// A <c>check</c> run's report counts the rows its results carry, no acceptance is verified whose
/// confirmation was not confirmed, <c>counted</c> agrees with the verdict and the confirmation, the
/// alarms and the binding agree with the rows, the disputes the integrity document lists are the rows'
/// own, the samples are those the report's seed chooses, and the provenance read the rows the results carry. A
/// <c>replay</c>'s report states its certificate, no certificate claims two kernels unless nanoda
/// settled acceptance, the alarms agree with the stages and the kernels, the binding and the
/// profile are the certificate's, and the commands a reader runs are the lines derived from the recipe. In both modes no message names a path of a machine. The documents
/// are read as they are: a member that is missing or of another kind is the violation
/// <see cref="UNREADABLE"/>, never an exception. Each violation names its rule by a fixed word.
/// </summary>
public static class ProofDocumentsValidator
{
    #region Constants

    /// <summary>A member a rule reads is missing or of another kind.</summary>
    public const string UNREADABLE = "unreadable";

    /// <summary>The rows are not the set's in order, or the report and the provenance read other rows.</summary>
    public const string ROWS = "rows";

    /// <summary>The report does not count the rows, or does not state the certificate, it was written from.</summary>
    public const string REPORT_COUNTS = "report_counts";

    /// <summary>An acceptance counted as verified whose confirmation was not confirmed.</summary>
    public const string VERIFIED_UNCONFIRMED = "verified_unconfirmed";

    /// <summary>A row's <c>counted</c> does not follow from its verdict and its confirmation.</summary>
    public const string COUNTED = "counted";

    /// <summary>The run says every accepted row was confirmed, and one was not, or the other way round.</summary>
    public const string FULLY_CONFIRMED = "fully_confirmed";

    /// <summary>An alarm that the rows raise is missing from the integrity document, or one stands there that they do not raise.</summary>
    public const string ALARMS_ROWS = "alarms_rows";

    /// <summary>A certificate claims two kernels while nanoda did not settle acceptance.</summary>
    public const string TWO_KERNELS = "two_kernels";

    /// <summary>The alarms, the outcome or the messages do not agree with the stages and the kernels.</summary>
    public const string ALARMS_STAGES = "alarms_stages";

    /// <summary>The documents name other bindings, or <c>not_bound</c> does not follow from the binding.</summary>
    public const string BINDING = "binding";

    /// <summary>The provenance names another profile or other versions than the certificate.</summary>
    public const string PROVENANCE = "provenance";

    /// <summary>A message names a path of a machine.</summary>
    public const string MESSAGE_PATH = "message_path";

    /// <summary>The samples are not those the report's seed chooses.</summary>
    public const string SAMPLE = "sample";

    /// <summary>The integrity document's disputes and counts are not those of the rows.</summary>
    public const string INTEGRITY_ROWS = "integrity_rows";

    /// <summary>The report lacks a sentence its rows ask for, or has one they do not.</summary>
    public const string SENTENCES = "sentences";

    /// <summary>A certificate's commands are not the lines derived from its recipe.</summary>
    public const string RECIPE_COMMANDS = "recipe_commands";

    /// <summary>The most violations that are listed: documents that hold together nowhere have one a row.</summary>
    public const int MAX_VIOLATIONS = 1_000;

    /// <summary>Every rule's word.</summary>
    public static readonly IReadOnlyList<string> RULES =
    [
        UNREADABLE, ROWS, REPORT_COUNTS, VERIFIED_UNCONFIRMED, COUNTED, FULLY_CONFIRMED, ALARMS_ROWS, TWO_KERNELS, ALARMS_STAGES, BINDING, PROVENANCE, MESSAGE_PATH, SAMPLE, INTEGRITY_ROWS, SENTENCES,
        RECIPE_COMMANDS
    ];

    #endregion

    #region Functions

    /// <summary>Holds the documents of a <c>check</c> run to each other.</summary>
    /// <param name="rows">The rows of the results, in the order they were written: read once, and none is kept, so they can be read from a file as they are asked for.</param>
    /// <param name="report">The report.</param>
    /// <param name="integrity">The integrity document.</param>
    /// <param name="provenance">The provenance.</param>
    /// <returns>The violations, at most <see cref="MAX_VIOLATIONS"/>; none when the documents agree.</returns>
    /// <exception cref="ArgumentNullException">There are no rows.</exception>
    public static IReadOnlyList<ProofViolationData> CheckRun(IEnumerable<JsonElement> rows, JsonElement report, JsonElement integrity, JsonElement provenance)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var found = new List<ProofViolationData>();
        var rules = new ProofCheckRunRules(found, report, integrity, provenance);
        foreach (var row in rows)
            rules.Add(row);

        rules.Finish();
        Binding(found, Text(report, "run", "binding"), Text(integrity, "summary", "binding"), null, Texts(integrity, "alarms"));
        Messages(found, "report.messages", report);
        return found;
    }

    /// <summary>Holds the documents of a <c>replay</c> to each other.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="report">The report.</param>
    /// <param name="integrity">The integrity document.</param>
    /// <param name="provenance">The provenance.</param>
    /// <returns>The violations, at most <see cref="MAX_VIOLATIONS"/>; none when the documents agree.</returns>
    public static IReadOnlyList<ProofViolationData> ReplayRun(JsonElement certificate, JsonElement report, JsonElement integrity, JsonElement provenance)
    {
        var found = new List<ProofViolationData>();
        ProofReplayRunRules.Report(found, certificate, report);
        ProofReplayRunRules.Kernels(found, certificate);
        ProofReplayRunRules.Stages(found, certificate, integrity);
        ProofReplayRunRules.Provenance(found, certificate, provenance);
        ProofReplayRunRules.Recipe(found, certificate);
        Binding(found, Text(report, "run", "binding"), Text(integrity, "summary", "binding"), Text(certificate, "dimensions", "execution_integrity", "binding"),
            Texts(integrity, "alarms"));

        Message(found, "certificate.refusal.message", Text(certificate, "refusal", "message"));
        foreach (var (verification, index) in Items(certificate, "stages", "full", "verifications").Select((verification, index) => (verification, index)))
            Message(found, $"certificate.stages.full.verifications[{index}].ending.message", Text(verification, "ending", "message"));

        Messages(found, "certificate.messages", certificate);
        Messages(found, "report.messages", report);
        return found;
    }

    #endregion

    #region Tools

    /// <summary>Adds a violation, unless as many are listed as there may be.</summary>
    internal static void Add(List<ProofViolationData> found, string rule, string detail)
    {
        if (found.Count < MAX_VIOLATIONS)
            found.Add(new ProofViolationData { Rule = rule, Detail = detail });
    }

    /// <summary>Adds a violation when two values differ, or an unreadable one when either is missing.</summary>
    internal static void Same<T>(List<ProofViolationData> found, string rule, string path, T? left, T? right, string other)
    {
        if (left is null || right is null)
            Add(found, UNREADABLE, $"{(left is null ? path : other)} is missing or of another kind");
        else if (!EqualityComparer<T>.Default.Equals(left, right))
            Add(found, rule, $"{path} is {Shown(left)} where {other} is {Shown(right)}");
    }

    /// <summary>A value as a violation shows it: a word of the documents or a number, never more than 64 characters.</summary>
    internal static string Shown(object? value)
    {
        var text = value switch
        {
            null => "null",
            bool flag => flag ? "true" : "false",
            string word => $"'{word}'",
            _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? ""
        };

        return text.Length <= 64 ? text : text[..64];
    }

    private static void Binding(List<ProofViolationData> found, string? report, string? integrity, string? certificate, IReadOnlyList<string> alarms)
    {
        Same(found, BINDING, "report.run.binding", report, integrity, "integrity.summary.binding");
        if (certificate is not null)
            Same(found, BINDING, "certificate.dimensions.execution_integrity.binding", certificate, integrity, "integrity.summary.binding");

        if (integrity is not null && (integrity != ProofRunWords.BOUND) != alarms.Contains(ProofRunWords.NOT_BOUND))
            Add(found, BINDING, $"integrity.alarms {(integrity == ProofRunWords.BOUND ? "has" : "lacks")} not_bound for the binding '{integrity}'");
    }

    private static void Messages(List<ProofViolationData> found, string path, JsonElement document)
    {
        foreach (var (message, index) in Texts(document, "messages").Select((message, index) => (message, index)))
            Message(found, $"{path}[{index}]", message);
    }

    /// <summary>Adds a violation when a message names a path of a machine.</summary>
    internal static void Message(List<ProofViolationData> found, string path, string? message)
    {
        if (ProofDocumentText.HoldsAbsolutePath(message))
            Add(found, MESSAGE_PATH, $"{path} names a path of a machine");
    }

    #endregion
}
