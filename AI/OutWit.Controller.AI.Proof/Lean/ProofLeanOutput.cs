using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// Reads what <c>lean --json</c> writes on its standard output about one assembled text, line by
/// line, within bounds: every line that opens a JSON object must be one message of Lean's
/// (a severity, a place, a text), or it is counted as unreadable; a line that opens none is
/// counted as foreign and otherwise ignored. It keeps the errors (each text cut to a bound) and
/// the whole texts of the information messages that stand where the controller's report stands
/// (the first column of the report's line); warnings and other information are counted only.
/// Nothing a line holds makes it throw.
/// </summary>
internal sealed class ProofLeanOutput : Processes.IProofProcessSink
{
    #region Constants

    /// <summary>How much of a message's text is kept, in characters.</summary>
    public const int TEXT_CAP = 1024;

    /// <summary>How much of a report's text is kept, in characters: a longer one is cut, and no longer reads as a report.</summary>
    public const int REPORT_CAP = 64 << 10;

    /// <summary>How many errors are kept; past it they are counted (Lean itself stops a file after 100).</summary>
    public const int ERROR_CAP = 1024;

    /// <summary>How many texts of messages at the report's place are kept; past it they are counted.</summary>
    public const int CANDIDATE_CAP = 8;

    private const int DEPTH = 16;
    private const string SEVERITY = "severity";
    private const string POSITION = "pos";
    private const string END_POSITION = "endPos";
    private const string LINE = "line";
    private const string COLUMN = "column";
    private const string DATA = "data";
    private const string FILE_NAME = "fileName";

    /// <summary>The words of the message Lean gives when a declaration reached its budget of heartbeats.</summary>
    private static readonly string[] BUDGET = ["maximum number of heartbeats", "(deterministic) timeout"];

    private static readonly JsonDocumentOptions OPTIONS = new() { MaxDepth = DEPTH };

    #endregion

    #region Fields

    private readonly int m_reportLine;
    private readonly List<ProofLeanMessage> m_errors = [];
    private readonly List<string> m_reports = [];
    private int m_order;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a reader of the messages about one text.
    /// </summary>
    /// <param name="reportLine">The line of the text the controller's report command stands on.</param>
    public ProofLeanOutput(int reportLine)
    {
        m_reportLine = reportLine;
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public void Line(string line)
    {
        var start = 0;
        while (start < line.Length && line[start] == ' ')
            start++;

        if (start == line.Length)
            return;

        if (line[start] != '{')
        {
            Foreign++;
            return;
        }

        var message = Read(line, out var text);
        if (message == null)
        {
            Unreadable++;
            return;
        }

        switch (message.Severity)
        {
            case ProofLeanSeverity.Error:
                Errors++;
                if (m_errors.Count < ERROR_CAP)
                    m_errors.Add(message);
                break;
            case ProofLeanSeverity.Warning:
                Warnings++;
                break;
            default:
                Informations++;
                if (message.Line == m_reportLine && message.Column == 0)
                {
                    Candidates++;
                    if (m_reports.Count < CANDIDATE_CAP)
                        m_reports.Add(text.Length > REPORT_CAP ? text[..REPORT_CAP] : text);
                }

                break;
        }
    }

    /// <inheritdoc />
    public void Overlong(long length)
    {
        OverlongLines++;
    }

    #endregion

    #region Tools

    /// <summary>One message of Lean's, or null when the line is not one; its whole text beside it.</summary>
    private ProofLeanMessage? Read(string line, out string text)
    {
        text = "";
        try
        {
            using var document = JsonDocument.Parse(line, OPTIONS);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(SEVERITY, out var severity) || severity.ValueKind != JsonValueKind.String
                || !root.TryGetProperty(DATA, out var data) || data.ValueKind != JsonValueKind.String
                || !Place(root, POSITION, out var line0, out var column0))
                return null;

            ProofLeanSeverity? kind = severity.GetString() switch
            {
                "information" => ProofLeanSeverity.Information,
                "warning" => ProofLeanSeverity.Warning,
                "error" => ProofLeanSeverity.Error,
                _ => null
            };
            if (kind == null || line0 < 1 || column0 < 0)
                return null;

            Place(root, END_POSITION, out var endLine, out _);
            var whole = data.GetString() ?? "";
            var file = root.TryGetProperty(FILE_NAME, out var name) && name.ValueKind == JsonValueKind.String ? name.GetString() ?? "" : "";
            text = whole;
            return new ProofLeanMessage
            {
                Order = m_order++,
                Severity = kind.Value,
                Line = line0,
                Column = column0,
                EndLine = Math.Max(0, endLine),
                FileName = Cut(file),
                Text = Cut(whole),
                IsBudget = kind == ProofLeanSeverity.Error && BUDGET.Any(words => whole.Contains(words, StringComparison.Ordinal))
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Reads a place (<c>{"line": n, "column": n}</c>) of a message.</summary>
    private static bool Place(JsonElement root, string name, out int line, out int column)
    {
        line = 0;
        column = 0;
        return root.TryGetProperty(name, out var place) && place.ValueKind == JsonValueKind.Object
            && place.TryGetProperty(LINE, out var lineValue) && lineValue.ValueKind == JsonValueKind.Number && lineValue.TryGetInt32(out line)
            && place.TryGetProperty(COLUMN, out var columnValue) && columnValue.ValueKind == JsonValueKind.Number && columnValue.TryGetInt32(out column);
    }

    private static string Cut(string text)
    {
        return text.Length > TEXT_CAP ? text[..TEXT_CAP] : text;
    }

    #endregion

    #region Properties

    /// <summary>The errors, in the order Lean gave them, at most <see cref="ERROR_CAP"/>.</summary>
    public IReadOnlyList<ProofLeanMessage> ErrorMessages => m_errors;

    /// <summary>The whole texts of the information messages at the report's place, at most <see cref="CANDIDATE_CAP"/>.</summary>
    public IReadOnlyList<string> ReportTexts => m_reports;

    /// <summary>How many information messages stood at the report's place.</summary>
    public int Candidates { get; private set; }

    /// <summary>How many errors Lean gave.</summary>
    public int Errors { get; private set; }

    /// <summary>How many warnings Lean gave.</summary>
    public int Warnings { get; private set; }

    /// <summary>How many information messages Lean gave.</summary>
    public int Informations { get; private set; }

    /// <summary>How many lines opened a JSON object and were no message.</summary>
    public int Unreadable { get; private set; }

    /// <summary>How many lines opened no JSON object (what something else printed).</summary>
    public int Foreign { get; private set; }

    /// <summary>How many lines were longer than the line cap, and were not read.</summary>
    public int OverlongLines { get; private set; }

    #endregion
}
