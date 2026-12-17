using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// Reads what <c>lean --json</c> writes on its standard output about one assembled text, line by
/// line, within bounds: every line that opens a JSON object must be one message of Lean's
/// (a severity, a place, a text), or it is counted as unreadable; a line that opens none is
/// counted as foreign and otherwise ignored. It keeps the errors (each text normalised and cut to
/// a bound: <see cref="Check.ProofCheckMessages"/>, since a message can name the machine's folders) and
/// the whole texts of the information messages that stand where the controller's report stands
/// (the first column of the report's line); warnings and other information are counted only.
/// Nothing a line holds makes it throw. The messages a pooled process answers with come in
/// another form, and are mapped into Lean's own words and places before they are taken
/// (<see cref="Message"/>), so that one reader and one classifier serve both paths.
/// </summary>
internal sealed class ProofLeanOutput : Processes.IProofProcessSink
{
    #region Constants

    /// <summary>How much of a message's text is kept, in characters, after it was normalised.</summary>
    public const int TEXT_CAP = Check.ProofCheckMessages.CAP;

    /// <summary>How much of a report's text is kept, in characters: a longer one is cut, and no longer reads as a report.</summary>
    public const int REPORT_CAP = 64 << 10;

    /// <summary>How many errors are kept; past it they are counted (Lean itself stops a file after 10,000, see <see cref="ProofLeanRun"/>).</summary>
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
    private readonly Check.ProofCheckRoots m_roots;
    private readonly List<ProofLeanMessage> m_errors = [];
    private readonly List<string> m_reports = [];
    private int m_order;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a reader of the messages about one text.
    /// </summary>
    /// <param name="reportLine">The line of the text the controller's report command stands on; 0: none.</param>
    /// <param name="roots">The folders of the machine a message may name; null: the user's home alone.</param>
    public ProofLeanOutput(int reportLine, Check.ProofCheckRoots? roots = null)
    {
        m_reportLine = reportLine;
        m_roots = roots ?? Check.ProofCheckRoots.Machine();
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

        if (!Read(line, out var severity, out var place, out var endLine, out var file, out var text))
        {
            Unreadable++;
            return;
        }

        Message(severity, place.Line, place.Column, endLine, file, text);
    }

    /// <inheritdoc />
    public void Overlong(long length)
    {
        OverlongLines++;
    }

    /// <summary>
    /// Takes one message in Lean's own words and places: its severity as <c>lean --json</c> names it
    /// (<c>information</c>, <c>warning</c>, <c>error</c>), its line in the text (the first is 1)
    /// and column (the first is 0), the line it ends on (0: none), the file it is about and its
    /// whole text. A reader of another form of the same messages maps them into these first. A
    /// severity of another name, or a place before the text, is counted as unreadable.
    /// </summary>
    /// <param name="severity">The severity's word.</param>
    /// <param name="line">The line it starts on.</param>
    /// <param name="column">The column it starts at.</param>
    /// <param name="endLine">The line it ends on; 0 when none was given.</param>
    /// <param name="fileName">The file it is about; empty when none was given.</param>
    /// <param name="text">What it says, whole.</param>
    public void Message(string severity, int line, int column, int endLine, string fileName, string text)
    {
        ProofLeanSeverity? kind = severity switch
        {
            "information" => ProofLeanSeverity.Information,
            "warning" => ProofLeanSeverity.Warning,
            "error" => ProofLeanSeverity.Error,
            _ => null
        };
        if (kind == null || line < 1 || column < 0)
        {
            Unreadable++;
            return;
        }

        var message = new ProofLeanMessage
        {
            Order = m_order++,
            Severity = kind.Value,
            Line = line,
            Column = column,
            EndLine = Math.Max(0, endLine),
            FileName = Check.ProofCheckMessages.Normalise(fileName, m_roots, TEXT_CAP),
            Text = kind == ProofLeanSeverity.Error ? Check.ProofCheckMessages.Normalise(text, m_roots, TEXT_CAP) : "",
            IsBudget = kind == ProofLeanSeverity.Error && BUDGET.Any(words => text.Contains(words, StringComparison.Ordinal))
        };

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

    /// <summary>Counts a message of another form that could not be read as one.</summary>
    public void Unread()
    {
        Unreadable++;
    }

    /// <summary>
    /// Reads a place of a message: a member that is an object <c>{"line": n, "column": n}</c> of
    /// two whole numbers, as <c>lean --json</c> and the read-eval-print loop both write it.
    /// </summary>
    /// <param name="root">The message.</param>
    /// <param name="name">The member: <c>pos</c> or <c>endPos</c>.</param>
    /// <param name="line">The line; 0 when there is no place.</param>
    /// <param name="column">The column; 0 when there is no place.</param>
    /// <returns>Whether the member is a place.</returns>
    public static bool Place(JsonElement root, string name, out int line, out int column)
    {
        line = 0;
        column = 0;
        return root.TryGetProperty(name, out var place) && place.ValueKind == JsonValueKind.Object
            && place.TryGetProperty(LINE, out var lineValue) && lineValue.ValueKind == JsonValueKind.Number && lineValue.TryGetInt32(out line)
            && place.TryGetProperty(COLUMN, out var columnValue) && columnValue.ValueKind == JsonValueKind.Number && columnValue.TryGetInt32(out column);
    }

    #endregion

    #region Tools

    /// <summary>The members of one message of <c>lean --json</c>; false when the line is not one.</summary>
    private static bool Read(string line, out string severity, out (int Line, int Column) place, out int endLine, out string file, out string text)
    {
        severity = "";
        place = default;
        endLine = 0;
        file = "";
        text = "";
        try
        {
            using var document = JsonDocument.Parse(line, OPTIONS);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(SEVERITY, out var word) || word.ValueKind != JsonValueKind.String
                || !root.TryGetProperty(DATA, out var data) || data.ValueKind != JsonValueKind.String
                || !Place(root, POSITION, out var startLine, out var startColumn))
                return false;

            Place(root, END_POSITION, out endLine, out _);
            severity = word.GetString() ?? "";
            place = (startLine, startColumn);
            file = root.TryGetProperty(FILE_NAME, out var name) && name.ValueKind == JsonValueKind.String ? name.GetString() ?? "" : "";
            text = data.GetString() ?? "";
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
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
