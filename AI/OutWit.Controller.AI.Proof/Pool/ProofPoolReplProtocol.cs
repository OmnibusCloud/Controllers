using System.Globalization;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// The forms of the read-eval-print loop (<c>leanprover-community/repl</c>), in one place: what
/// the pool writes to a pooled process, and how the loop's answers are mapped into what Lean says
/// about an item, so that the reader and the classifier of the fresh path read them unchanged.
/// <para>
/// What is written. The item's text is the fresh path's, byte for byte, cut in two: its import
/// lines (the profile's modules and the controller's own) go once, as the first command of a
/// process, with no environment, which imports them; the rest goes as the item's command, run in
/// the environment that first command left (<c>"env"</c>), which the loop does not change: each
/// command starts from that environment and leaves a new one beside it, so an item never sees
/// what an earlier one declared, opened or set. A command is one line of JSON and a blank line.
/// Its text is written as UTF-8, with only the quote, the backslash and the control characters
/// escaped: Lean's reader of JSON takes a character beyond the basic plane written as two
/// escaped halves as two characters, so such a character goes unescaped.
/// </para>
/// <para>
/// What is read. An answer to a command is <c>{"env": n, "messages": [...], ...}</c>, an error of
/// the loop's own is <c>{"message": "..."}</c>. The loop's messages differ from those of
/// <c>lean --json</c> in two things, mapped here: a place is counted from the command's first
/// line, so the import lines are added to every line; and the severity of information is named
/// <c>info</c> (<c>trace</c> is in the loop's words too, and is information as well). The text of
/// a message comes with its spaces at either end cut, which no rule of the reader depends on.
/// Anything else (another severity, a place that is no place, a member of another kind) is a
/// message the reader cannot read.
/// </para>
/// </summary>
internal static class ProofPoolReplProtocol
{
    #region Constants

    /// <summary>How much of an error of the loop's own is kept, in characters.</summary>
    public const int SAID_CAP = 1024;

    private const int DEPTH = 16;
    private const char LINE_FEED = '\n';
    private const string COMMAND = "cmd";
    private const string ENV = "env";
    private const string MESSAGES = "messages";
    private const string MESSAGE = "message";
    private const string SEVERITY = "severity";
    private const string POSITION = "pos";
    private const string END_POSITION = "endPos";
    private const string DATA = "data";

    private static readonly JsonDocumentOptions OPTIONS = new() { MaxDepth = DEPTH };

    #endregion

    #region Functions

    /// <summary>
    /// The import lines of an item's text: what a pooled process imports once.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>Its first <see cref="ProofLeanItem.ImportLines"/> lines, each with its line feed.</returns>
    public static string Header(ProofLeanItem item)
    {
        return item.Assembly.Text[..Cut(item)];
    }

    /// <summary>
    /// The lines of an item's text after its import lines: what a pooled process is asked.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The rest of the text.</returns>
    public static string Body(ProofLeanItem item)
    {
        return item.Assembly.Text[Cut(item)..];
    }

    /// <summary>
    /// The command that imports a header into a new environment: <c>{"cmd": "..."}</c>.
    /// </summary>
    /// <param name="header">The import lines.</param>
    /// <returns>The command, one line without its end.</returns>
    public static string Import(string header)
    {
        var json = new StringBuilder(header.Length + 16);
        json.Append("{\"").Append(COMMAND).Append("\": ");
        Append(json, header);
        return json.Append('}').ToString();
    }

    /// <summary>
    /// The command that runs a text in an environment: <c>{"cmd": "...", "env": n}</c>.
    /// </summary>
    /// <param name="body">The text.</param>
    /// <param name="env">The environment.</param>
    /// <returns>The command, one line without its end.</returns>
    public static string Command(string body, int env)
    {
        var json = new StringBuilder(body.Length + 32);
        json.Append("{\"").Append(COMMAND).Append("\": ");
        Append(json, body);
        json.Append(", \"").Append(ENV).Append("\": ").Append(env.ToString(CultureInfo.InvariantCulture));
        return json.Append('}').ToString();
    }

    /// <summary>
    /// Reads one answer of the loop, and gives its messages to a reader of Lean's messages in
    /// Lean's own words and places.
    /// </summary>
    /// <param name="text">The answer.</param>
    /// <param name="lineOffset">The lines before the command's first line in the item's text: its import lines.</param>
    /// <param name="output">The reader the messages go to.</param>
    /// <returns>What the answer is.</returns>
    public static ProofPoolReplAnswer Read(string text, int lineOffset, ProofLeanOutput output)
    {
        if (string.IsNullOrWhiteSpace(text))
            return ProofPoolReplAnswer.UNREADABLE;

        try
        {
            using var document = JsonDocument.Parse(text, OPTIONS);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return ProofPoolReplAnswer.UNREADABLE;

            if (root.TryGetProperty(ENV, out var env))
            {
                if (env.ValueKind != JsonValueKind.Number || !env.TryGetInt32(out var number) || number < 0)
                    return ProofPoolReplAnswer.UNREADABLE;

                var count = 0;
                if (root.TryGetProperty(MESSAGES, out var messages))
                {
                    if (messages.ValueKind != JsonValueKind.Array)
                        return ProofPoolReplAnswer.UNREADABLE;

                    foreach (var message in messages.EnumerateArray())
                    {
                        count++;
                        Take(message, lineOffset, output);
                    }
                }

                return new ProofPoolReplAnswer { Kind = ProofPoolReplKind.Answer, Env = number, Messages = count };
            }

            if (root.TryGetProperty(MESSAGE, out var said) && said.ValueKind == JsonValueKind.String)
            {
                var words = said.GetString() ?? "";
                return new ProofPoolReplAnswer { Kind = ProofPoolReplKind.Refused, Said = words.Length > SAID_CAP ? words[..SAID_CAP] : words };
            }

            return ProofPoolReplAnswer.UNREADABLE;
        }
        catch (JsonException)
        {
            return ProofPoolReplAnswer.UNREADABLE;
        }
    }

    /// <summary>
    /// The word of <c>lean --json</c> for a severity in the loop's words; any other word as it is,
    /// which the reader of Lean's messages does not read.
    /// </summary>
    /// <param name="word">The loop's word.</param>
    /// <returns>Lean's word.</returns>
    public static string Severity(string word)
    {
        return word switch
        {
            "info" or "trace" => "information",
            _ => word
        };
    }

    #endregion

    #region Tools

    /// <summary>Gives one message of an answer to the reader, its places moved by the import lines.</summary>
    private static void Take(JsonElement message, int lineOffset, ProofLeanOutput output)
    {
        if (message.ValueKind != JsonValueKind.Object
            || !message.TryGetProperty(SEVERITY, out var severity) || severity.ValueKind != JsonValueKind.String
            || !message.TryGetProperty(DATA, out var data) || data.ValueKind != JsonValueKind.String
            || !ProofLeanOutput.Place(message, POSITION, out var line, out var column) || line < 1)
        {
            output.Unread();
            return;
        }

        var endLine = ProofLeanOutput.Place(message, END_POSITION, out var end, out _) && end >= 1 ? end + lineOffset : 0;
        output.Message(Severity(severity.GetString() ?? ""), line + lineOffset, column, endLine, "", data.GetString() ?? "");
    }

    /// <summary>Where the import lines of an item's text end.</summary>
    private static int Cut(ProofLeanItem item)
    {
        var text = item.Assembly.Text;
        var at = 0;
        for (var line = 0; line < item.ImportLines; line++)
        {
            var end = text.IndexOf(LINE_FEED, at);
            if (end < 0)
                return text.Length;

            at = end + 1;
        }

        return at;
    }

    /// <summary>Writes a JSON string: the quote, the backslash and the control characters escaped, everything else as it is.</summary>
    private static void Append(StringBuilder json, string text)
    {
        json.Append('"');
        foreach (var character in text)
        {
            switch (character)
            {
                case '"':
                    json.Append("\\\"");
                    break;
                case '\\':
                    json.Append("\\\\");
                    break;
                case '\n':
                    json.Append("\\n");
                    break;
                case '\r':
                    json.Append("\\r");
                    break;
                case '\t':
                    json.Append("\\t");
                    break;
                default:
                    if (character < ' ')
                        json.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    else
                        json.Append(character);
                    break;
            }
        }

        json.Append('"');
    }

    #endregion
}
