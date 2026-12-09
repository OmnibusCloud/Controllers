using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The reading of a stranger's JSON document a <c>replay</c> takes (the manifest, the challenge): an object's members
/// once each, by their names, only those the document's schema lists; values of the kind each member is. Every rule
/// broken is one fixed sentence that names the member, never more of the input; nothing throws for what the document
/// holds.
/// </summary>
internal sealed class ProofReplayJson
{
    #region Fields

    private readonly List<string> m_problems;

    #endregion

    #region Constructors

    /// <summary>Makes the reading of one document.</summary>
    /// <param name="problems">Takes a sentence for each rule a member breaks.</param>
    public ProofReplayJson(List<string> problems)
    {
        m_problems = problems;
    }

    #endregion

    #region Functions

    /// <summary>
    /// The members of an object, each once and each one the schema lists.
    /// </summary>
    /// <param name="element">The object.</param>
    /// <param name="what">What it is, for a sentence: <c>the manifest</c>, <c>'export'</c>.</param>
    /// <param name="allowed">The members its schema lists.</param>
    /// <returns>The members by name; null when it is no object, a member is given twice or not listed.</returns>
    public Dictionary<string, JsonElement>? Members(JsonElement element, string what, IReadOnlyCollection<string> allowed)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            m_problems.Add($"{what} must be an object");
            return null;
        }

        var members = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var member in element.EnumerateObject())
        {
            if (!allowed.Contains(member.Name))
            {
                m_problems.Add($"{what} holds a member its schema does not list");
                return null;
            }

            if (!members.TryAdd(member.Name, member.Value))
            {
                m_problems.Add($"{what} gives a member twice");
                return null;
            }
        }

        return members;
    }

    /// <summary>A member that must be a text.</summary>
    /// <param name="members">The object's members.</param>
    /// <param name="name">The member.</param>
    /// <param name="rule">Whether the text keeps its rule; null: any text.</param>
    /// <param name="problem">The sentence when it is missing, no text, or breaks the rule.</param>
    /// <returns>The text; null when it does not hold.</returns>
    public string? Text(Dictionary<string, JsonElement> members, string name, Func<string, bool>? rule, string problem)
    {
        if (members.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { } text && (rule is null || rule(text)))
            return text;

        m_problems.Add(problem);
        return null;
    }

    /// <summary>A member that must be a whole number in a range.</summary>
    /// <param name="members">The object's members.</param>
    /// <param name="name">The member.</param>
    /// <param name="least">The least value.</param>
    /// <param name="most">The greatest value.</param>
    /// <param name="problem">The sentence when it is missing, no whole number, or out of the range.</param>
    /// <returns>The number; null when it does not hold.</returns>
    public long? Number(Dictionary<string, JsonElement> members, string name, long least, long most, string problem)
    {
        if (members.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) && number >= least && number <= most)
            return number;

        m_problems.Add(problem);
        return null;
    }

    /// <summary>A member that must be a list of texts, each keeping a rule, each once, so many of them.</summary>
    /// <param name="members">The object's members.</param>
    /// <param name="name">The member.</param>
    /// <param name="least">The fewest items.</param>
    /// <param name="most">The most items.</param>
    /// <param name="rule">Whether an item keeps its rule.</param>
    /// <param name="problem">The sentence when it does not hold.</param>
    /// <returns>The texts; null when it does not hold.</returns>
    public List<string>? Texts(Dictionary<string, JsonElement> members, string name, int least, int most, Func<string, bool> rule, string problem)
    {
        if (!members.TryGetValue(name, out var value) || value.ValueKind != JsonValueKind.Array || value.GetArrayLength() < least || value.GetArrayLength() > most)
        {
            m_problems.Add(problem);
            return null;
        }

        var texts = new List<string>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || item.GetString() is not { } text || !rule(text) || texts.Contains(text, StringComparer.Ordinal))
            {
                m_problems.Add(problem);
                return null;
            }

            texts.Add(text);
        }

        return texts;
    }

    /// <summary>Whether a member is absent or null.</summary>
    /// <param name="members">The object's members.</param>
    /// <param name="name">The member.</param>
    /// <returns>True when it is.</returns>
    public static bool IsNull(Dictionary<string, JsonElement> members, string name)
    {
        return !members.TryGetValue(name, out var value) || value.ValueKind == JsonValueKind.Null;
    }

    /// <summary>Adds a sentence.</summary>
    /// <param name="problem">The sentence.</param>
    public void Add(string problem)
    {
        m_problems.Add(problem);
    }

    /// <summary>Reads a document's bytes as JSON within a depth.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <param name="depth">The deepest nesting allowed.</param>
    /// <returns>The document; null when the bytes are no JSON of that depth.</returns>
    public static JsonDocument? Parse(ReadOnlyMemory<byte> bytes, int depth)
    {
        try
        {
            return JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = depth, AllowTrailingCommas = false, CommentHandling = JsonCommentHandling.Disallow });
        }
        catch (JsonException)
        {
            return null;
        }
    }

    #endregion

    #region Properties

    /// <summary>Whether no rule was broken so far.</summary>
    public bool Holds => m_problems.Count == 0;

    #endregion
}
