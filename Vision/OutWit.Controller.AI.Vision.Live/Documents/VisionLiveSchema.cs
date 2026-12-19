using System.Text.Json;
using System.Text.RegularExpressions;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// A JSON Schema (draft 2020-12) of the kind the controller publishes for its documents, checked
/// for the keywords those schemas use and for no other. A schema that names a keyword this check
/// does not know, or refers anywhere but to its own <c>$defs</c>, is refused when it is loaded, so
/// a document is never held to half of its schema. What is wrong with a value is said with the
/// JSON path of the place. The check goes as deep as the value does (a document is read with at
/// most 64 levels), and a chain of references that never reaches a value is cut.
/// </summary>
internal sealed class VisionLiveSchema
{
    #region Constants

    /// <summary>How deep the check of one value may go, references included.</summary>
    public const int MAX_DEPTH = 256;

    private const string DEFS = "#/$defs/";

    private static readonly HashSet<string> ANNOTATIONS = new(StringComparer.Ordinal) { "$schema", "$id", "$defs", "title", "description" };

    private static readonly HashSet<string> KEYWORDS = new(StringComparer.Ordinal)
    {
        "type", "enum", "const", "required", "properties", "additionalProperties", "maxProperties", "items", "minItems", "maxItems", "uniqueItems",
        "minimum", "maximum", "minLength", "maxLength", "pattern", "allOf", "anyOf", "oneOf", "not", "if", "then", "else", "$ref"
    };

    private static readonly HashSet<string> TYPES = new(StringComparer.Ordinal) { "object", "array", "string", "number", "integer", "boolean", "null" };

    private static readonly TimeSpan PATTERN_TIMEOUT = TimeSpan.FromSeconds(2);

    #endregion

    #region Fields

    private readonly JsonElement m_root;
    private readonly Dictionary<string, Regex> m_patterns = new(StringComparer.Ordinal);

    #endregion

    #region Constructors

    private VisionLiveSchema(string name, JsonElement root)
    {
        Name = name;
        m_root = root;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Loads a schema from a file.
    /// </summary>
    /// <param name="path">The schema's file.</param>
    /// <returns>The schema.</returns>
    /// <exception cref="InvalidDataException">The schema uses a keyword, a type or a reference this check does not know.</exception>
    /// <exception cref="JsonException">The file is not JSON.</exception>
    public static VisionLiveSchema Load(string path)
    {
        return Parse(Path.GetFileName(path), File.ReadAllText(path));
    }

    /// <summary>
    /// Reads a schema from its text.
    /// </summary>
    /// <param name="name">What the schema is called in a message.</param>
    /// <param name="json">The schema.</param>
    /// <returns>The schema.</returns>
    /// <exception cref="InvalidDataException">The schema uses a keyword, a type or a reference this check does not know.</exception>
    /// <exception cref="JsonException">The text is not JSON.</exception>
    public static VisionLiveSchema Parse(string name, string json)
    {
        using var document = JsonDocument.Parse(json);
        var schema = new VisionLiveSchema(name, document.RootElement.Clone());
        schema.Learn();
        return schema;
    }

    /// <summary>
    /// Says what is wrong with a value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="maxErrors">The most faults said.</param>
    /// <returns>One sentence a fault, each starting with the JSON path of its place; none when the value is valid.</returns>
    public IReadOnlyList<string> Check(JsonElement value, int maxErrors)
    {
        var errors = new List<string>();
        var check = new VisionLiveSchemaCheck(this, errors, Math.Max(1, maxErrors));
        check.Holds(m_root, value, "$", 0);
        return errors;
    }

    /// <summary>The part of the schema a reference names.</summary>
    /// <param name="reference">The reference: <c>#/$defs/name</c>.</param>
    /// <returns>The part.</returns>
    internal JsonElement Resolve(string reference)
    {
        return m_root.GetProperty("$defs").GetProperty(reference[DEFS.Length..]);
    }

    /// <summary>The compiled form of a pattern of the schema.</summary>
    /// <param name="pattern">The pattern as the schema writes it.</param>
    /// <returns>The expression.</returns>
    internal Regex Pattern(string pattern)
    {
        return m_patterns[pattern];
    }

    /// <summary>
    /// Learns a schema without recursion: every keyword must be one this check knows, every type
    /// one it knows, every reference one into its own <c>$defs</c>, and every pattern is compiled once.
    /// </summary>
    private void Learn()
    {
        var pending = new Stack<(JsonElement Schema, string Place)>();
        pending.Push((m_root, "#"));
        if (m_root.ValueKind == JsonValueKind.Object && m_root.TryGetProperty("$defs", out var defs) && defs.ValueKind == JsonValueKind.Object)
        {
            foreach (var def in defs.EnumerateObject())
                pending.Push((def.Value, $"#/$defs/{def.Name}"));
        }

        while (pending.Count > 0)
        {
            var (schema, place) = pending.Pop();
            if (schema.ValueKind is JsonValueKind.True or JsonValueKind.False)
                continue;

            if (schema.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"{Name}: {place} is no schema");

            foreach (var keyword in schema.EnumerateObject())
                LearnKeyword(keyword, $"{place}/{keyword.Name}", pending);
        }
    }

    private void LearnKeyword(JsonProperty keyword, string at, Stack<(JsonElement Schema, string Place)> pending)
    {
        if (ANNOTATIONS.Contains(keyword.Name))
            return;

        if (!KEYWORDS.Contains(keyword.Name))
            throw new InvalidDataException($"{Name}: {at} uses '{keyword.Name}', which this tool does not check");

        switch (keyword.Name)
        {
            case "type":
                foreach (var type in keyword.Value.ValueKind == JsonValueKind.Array ? keyword.Value.EnumerateArray().ToArray() : [keyword.Value])
                {
                    if (!TYPES.Contains(type.GetString() ?? ""))
                        throw new InvalidDataException($"{Name}: {at} names the type '{type}', which this tool does not check");
                }

                break;
            case "$ref":
                var reference = keyword.Value.GetString() ?? "";
                if (!reference.StartsWith(DEFS, StringComparison.Ordinal) || !m_root.TryGetProperty("$defs", out var defs) || !defs.TryGetProperty(reference[DEFS.Length..], out _))
                    throw new InvalidDataException($"{Name}: {at} refers to '{reference}', which is not one of its own definitions");
                break;
            case "properties":
                foreach (var property in keyword.Value.EnumerateObject())
                    pending.Push((property.Value, $"{at}/{property.Name}"));
                break;
            case "allOf":
            case "anyOf":
            case "oneOf":
                var part = 0;
                foreach (var item in keyword.Value.EnumerateArray())
                    pending.Push((item, $"{at}/{part++}"));
                break;
            case "items":
            case "additionalProperties":
            case "not":
            case "if":
            case "then":
            case "else":
                pending.Push((keyword.Value, at));
                break;
            case "pattern":
                var pattern = keyword.Value.GetString() ?? "";
                if (!m_patterns.ContainsKey(pattern))
                    m_patterns[pattern] = new Regex(Anchored(pattern), RegexOptions.CultureInvariant, PATTERN_TIMEOUT);
                break;
        }
    }

    /// <summary>A schema's <c>$</c> is the end of the text; .NET's is also the place before a last line feed.</summary>
    private static string Anchored(string pattern)
    {
        return pattern.EndsWith('$') && !pattern.EndsWith("\\$", StringComparison.Ordinal) ? pattern[..^1] + "\\z" : pattern;
    }

    #endregion

    #region Properties

    /// <summary>The schema's file name.</summary>
    public string Name { get; }

    #endregion
}
