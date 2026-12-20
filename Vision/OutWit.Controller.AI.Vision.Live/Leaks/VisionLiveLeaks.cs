using System.Text.Json;
using System.Text.RegularExpressions;

namespace OutWit.Controller.AI.Vision.Live.Leaks;

/// <summary>
/// What no document of the controller, no archive entry, no PNG chunk and no line of this tool may hold: the name of a
/// machine or of its user, the id of a node, a path of a machine, a time of a machine. The names are the ones the
/// command line's names file lists, and this machine's, as whole words in any case; a node's id is a GUID, and no
/// document holds one; a path is an absolute path of any platform's shape; a time is a time of day or a date, and the
/// only date a document may hold is a COCO file's <c>info.date_created</c>, the day the dataset was assembled, from the server.
/// A mask's RLE is text of its own alphabet (digits, letters, ':', a backslash), held by the format to the mask's runs:
/// it is neither a name, a path nor a time, and is not looked at. What the tool itself may print (the ids of its own jobs
/// and blobs, the files and folders it was given) is allowed, and taken out of a line before the line is looked at. A
/// finding says what kind of thing was found and where, and never the thing.
/// </summary>
internal sealed class VisionLiveLeaks
{
    #region Constants

    /// <summary>A machine's name or its user's.</summary>
    public const string NAME = "a machine's or a user's name";

    /// <summary>A node's id.</summary>
    public const string NODE_ID = "a node's id (a GUID)";

    /// <summary>A path of a machine.</summary>
    public const string PATH = "a path of a machine";

    /// <summary>A time of a machine.</summary>
    public const string TIME = "a time of a machine";

    /// <summary>The shortest name looked for: a shorter one would be found in ordinary words.</summary>
    public const int MIN_NAME_CHARACTERS = 3;

    /// <summary>The most findings kept of one file.</summary>
    public const int MAX_FINDINGS = 20;

    private static readonly Regex GUID = new(@"(?<![0-9A-Fa-f-])(?:[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}|[0-9A-Fa-f]{32})(?![0-9A-Fa-f-])",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

    private static readonly Regex ABSOLUTE_PATH = new(
        @"(?:(?<![A-Za-z0-9])[A-Za-z]:[\\/])|(?:\\\\[A-Za-z0-9._$-]+\\)|(?:file://)|(?:(?<![A-Za-z0-9._-])~[\\/])"
        + @"|(?:(?<![A-Za-z0-9._~-])/(?:home|Users|tmp|var|private|opt|root|mnt|Volumes|usr|etc|srv|run|media|Library|Applications|System)(?:/|$))",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

    private static readonly Regex TIME_OF_DAY = new(@"(?<![\d.:])\d{1,2}:\d{2}(?::\d{2})?(?![\d:])", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

    private static readonly Regex DATE = new(@"(?<!\d)\d{4}-\d{2}-\d{2}(?!\d)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

    /// <summary>The masks of a COCO file: compressed RLE, of its own alphabet.</summary>
    private static readonly Regex RLE_PLACE = new(@"^\$\.annotations\[\d+\]\.segmentation\.counts$", RegexOptions.CultureInvariant);

    /// <summary>The one place a document may hold a date: a COCO file's day of assembly, from the server.</summary>
    private const string DATE_PLACE = "$.info.date_created";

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
    /// <param name="names">The names of machines and users, and the node ids, looked for; a name shorter than <see cref="MIN_NAME_CHARACTERS"/> is not.</param>
    public VisionLiveLeaks(IEnumerable<string> names)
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
    /// What a line the tool prints holds that it may not: a name, a node's id, a path or a date (the tool prints its own
    /// durations, which are no time of a machine, and no date of its own).
    /// </summary>
    /// <param name="line">The line; null holds nothing.</param>
    /// <returns>The kind of the first thing found; null when the line may be printed.</returns>
    public string? Find(string? line)
    {
        if (string.IsNullOrEmpty(line))
            return null;

        var rest = Unallowed(line);
        if (HoldsName(rest))
            return NAME;

        if (GUID.IsMatch(rest))
            return NODE_ID;

        if (ABSOLUTE_PATH.IsMatch(rest))
            return PATH;

        return DATE.IsMatch(rest) ? TIME : null;
    }

    /// <summary>
    /// What a text of a document or an archive holds that it may not: a name, a node's id, a path or a time.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="dates">Whether a date is allowed in it.</param>
    /// <returns>The kind of the first thing found; null when it holds none.</returns>
    public string? FindInText(string? text, bool dates = false)
    {
        if (string.IsNullOrEmpty(text))
            return null;

        if (HoldsName(text))
            return NAME;

        if (GUID.IsMatch(text))
            return NODE_ID;

        if (ABSOLUTE_PATH.IsMatch(text))
            return PATH;

        return TIME_OF_DAY.IsMatch(text) || (!dates && DATE.IsMatch(text)) ? TIME : null;
    }

    /// <summary>
    /// What the values of a document hold that they may not: every string and every member's name, read without
    /// recursion; a mask's RLE is not looked at.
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
                        if (FindInText(member.Name) is { } inName)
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
                    if (!RLE_PLACE.IsMatch(path) && FindInText(value.GetString(), dates: path == DATE_PLACE) is { } kind)
                        found.Add($"{place} {path}: holds {kind}");
                    break;
            }
        }

        return found;
    }

    /// <summary>
    /// What the documents of a file hold that they may not: one JSON document, or JSON lines each read alone. A file
    /// that is no JSON is said by the schema check, not here.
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

    private bool HoldsName(string text)
    {
        return m_names.Any(name => HoldsWord(text, name));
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

    #region Properties

    /// <summary>How many names are looked for.</summary>
    public int Names => m_names.Count;

    #endregion
}
