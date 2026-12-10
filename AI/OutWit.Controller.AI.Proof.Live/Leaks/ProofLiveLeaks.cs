using System.Text.Json;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Live.Leaks;

/// <summary>
/// What no document of the controller and no line of this tool may hold: the name of a machine
/// or of its user, the id of a node, a path of a machine. A node's id is a GUID, and no document
/// holds a GUID; the names are the fleet's that the environment lists, and this machine's, as
/// whole words in any case; a path is one of any platform's shapes, by the rule the
/// controller's writers hold their messages to (<see cref="ProofDocumentText.HoldsAbsolutePath"/>).
/// What the tool itself may print (the ids of its own jobs and blobs, the files and folders it was
/// given) is allowed, and taken out of a line before the line is looked at. A finding says what
/// kind of thing was found and where, and never the thing.
/// </summary>
internal sealed class ProofLiveLeaks
{
    #region Constants

    /// <summary>A machine's name or its user's.</summary>
    public const string NAME = "a machine's or a user's name";

    /// <summary>A node's id.</summary>
    public const string NODE_ID = "a node's id (a GUID)";

    /// <summary>A path of a machine.</summary>
    public const string PATH = "a path of a machine";

    /// <summary>The shortest name looked for: a shorter one would be found in ordinary words.</summary>
    public const int MIN_NAME_CHARACTERS = 3;

    /// <summary>The most findings kept of one document.</summary>
    public const int MAX_FINDINGS = 20;

    /// <summary>
    /// The places of a certificate that hold the job owner's own text, given back as it was given:
    /// a Lean text, whose slashes and comments are not paths of a machine, is not held to the rule of
    /// paths (it is still held to the names and the ids).
    /// </summary>
    private static readonly Regex OWNERS_TEXT = new(@"^\$\.claim\.challenge\.modules\[\d+\]\.text$", RegexOptions.CultureInvariant);

    private static readonly Regex GUID = new(@"(?<![0-9A-Fa-f-])(?:[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}|[0-9A-Fa-f]{32})(?![0-9A-Fa-f-])",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

    #endregion

    #region Fields

    private readonly IReadOnlyList<string> m_names;
    private readonly List<string> m_allowed = [];
    private readonly object m_lock = new();

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the rule.
    /// </summary>
    /// <param name="names">The names of machines and users looked for; a name shorter than <see cref="MIN_NAME_CHARACTERS"/> is not.</param>
    public ProofLiveLeaks(IEnumerable<string> names)
    {
        m_names = [.. names.Select(name => name.Trim()).Where(name => name.Length >= MIN_NAME_CHARACTERS).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    #endregion

    #region Functions

    /// <summary>
    /// Allows a text the tool prints of its own: a job's or a blob's id, a file or a folder it was given.
    /// </summary>
    /// <param name="text">The text; blank is ignored.</param>
    public void Allow(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        lock (m_lock)
        {
            if (!m_allowed.Contains(text, StringComparer.Ordinal))
                m_allowed.Add(text);
        }
    }

    /// <summary>Allows a job's or a blob's id in both its spellings.</summary>
    /// <param name="id">The id.</param>
    public void Allow(Guid id)
    {
        Allow(id.ToString("D"));
        Allow(id.ToString("N"));
    }

    /// <summary>
    /// What a line holds that it may not.
    /// </summary>
    /// <param name="line">The line; null holds nothing.</param>
    /// <returns>The kind of the first thing found; null when the line may be printed.</returns>
    public string? Find(string? line)
    {
        return Find(line, paths: true);
    }

    /// <summary>
    /// What the values of a document hold that they may not: every string and every member's name,
    /// read without recursion.
    /// </summary>
    /// <param name="root">The document.</param>
    /// <param name="place">What the document is called in a finding: its file, a row's line.</param>
    /// <returns>The findings, each the place and the kind, at most <see cref="MAX_FINDINGS"/>.</returns>
    public IReadOnlyList<string> Find(JsonElement root, string place)
    {
        var found = new List<string>();
        var pending = new Stack<(JsonElement Value, string Path)>();
        pending.Push((root, "$"));
        while (pending.Count > 0 && found.Count < MAX_FINDINGS)
        {
            var (value, path) = pending.Pop();
            switch (value.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var member in value.EnumerateObject())
                    {
                        if (Find(member.Name, paths: true) is { } inName)
                            found.Add($"{place} {path}: a member's name holds {inName}");

                        pending.Push((member.Value, $"{path}.{member.Name}"));
                    }

                    break;
                case JsonValueKind.Array:
                    var index = 0;
                    foreach (var item in value.EnumerateArray())
                        pending.Push((item, $"{path}[{index++}]"));
                    break;
                case JsonValueKind.String:
                    if (Find(value.GetString(), paths: !OWNERS_TEXT.IsMatch(path)) is { } kind)
                        found.Add($"{place} {path}: holds {kind}");
                    break;
            }
        }

        return found;
    }

    /// <summary>
    /// What the documents of a file hold that they may not: one JSON document, or JSON lines each
    /// read alone. A file that is no JSON is said by the schema check, not here.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="lines">Whether it is JSON lines.</param>
    /// <returns>The findings, at most <see cref="MAX_FINDINGS"/>.</returns>
    public IReadOnlyList<string> FindInFile(string path, bool lines)
    {
        var name = Path.GetFileName(path);
        var found = new List<string>();
        try
        {
            if (!lines)
            {
                using var document = JsonDocument.Parse(File.ReadAllBytes(path));
                return Find(document.RootElement, name);
            }

            var number = 0;
            foreach (var line in File.ReadLines(path))
            {
                number++;
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                using var row = JsonDocument.Parse(line);
                found.AddRange(Find(row.RootElement, $"{name} line {number}"));
                if (found.Count >= MAX_FINDINGS)
                    break;
            }
        }
        catch (JsonException)
        {
            // What is no JSON is the schema check's to say.
        }

        return found.Take(MAX_FINDINGS).ToList();
    }

    #endregion

    #region Tools

    private string? Find(string? text, bool paths)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        var rest = Unallowed(text);
        if (m_names.Any(name => HoldsWord(rest, name)))
            return NAME;

        if (GUID.IsMatch(rest))
            return NODE_ID;

        return paths && ProofDocumentText.HoldsAbsolutePath(rest) ? PATH : null;
    }

    /// <summary>The text with what the tool may print of its own taken out of it.</summary>
    private string Unallowed(string text)
    {
        lock (m_lock)
        {
            foreach (var allowed in m_allowed.OrderByDescending(allowed => allowed.Length))
                text = text.Replace(allowed, " ", StringComparison.OrdinalIgnoreCase);
        }

        return text;
    }

    /// <summary>Whether a text holds a name as a whole word, in any case: neither a letter, a digit, a hyphen nor an underscore stands beside it.</summary>
    private static bool HoldsWord(string text, string name)
    {
        for (var at = text.IndexOf(name, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(name, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var end = at + name.Length;
            if ((at == 0 || !IsNamePart(text[at - 1])) && (end >= text.Length || !IsNamePart(text[end])))
                return true;
        }

        return false;
    }

    private static bool IsNamePart(char character)
    {
        return char.IsLetterOrDigit(character) || character is '-' or '_';
    }

    #endregion
}
