using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// Says whether a JSON value is valid by a JSON Schema, for the keywords the schemas of this
/// controller use and for no other: a schema that starts using a keyword this check does not know
/// fails the tests that hold it, until the keyword is taught here. It is the tests' own reading of
/// the schema, so a document is held to "valid exactly when the schema allows it" without a second
/// opinion from the code under test. A reference is local: <c>#/$defs/name</c>.
/// </summary>
internal sealed class ProofSchemaCheck
{
    #region Constants

    private static readonly HashSet<string> ANNOTATIONS = new(StringComparer.Ordinal) { "$schema", "$id", "$defs", "title", "description" };

    private static readonly HashSet<string> KEYWORDS = new(StringComparer.Ordinal)
    {
        "type", "required", "additionalProperties", "properties", "maxProperties", "enum", "const", "pattern", "minLength", "maxLength", "minItems", "maxItems",
        "uniqueItems", "items", "minimum", "maximum", "allOf", "anyOf", "oneOf", "not", "if", "then", "else", "$ref"
    };

    private const string DEFS = "#/$defs/";

    #endregion

    #region Fields

    private readonly JsonElement m_root;

    #endregion

    #region Constructors

    /// <summary>A check by a schema.</summary>
    /// <param name="root">The schema, whose <c>$defs</c> references resolve to.</param>
    public ProofSchemaCheck(JsonElement root)
    {
        m_root = root;
    }

    #endregion

    #region Functions

    /// <summary>Whether a value is valid by the whole schema.</summary>
    /// <param name="value">The value.</param>
    /// <returns>True when every keyword holds.</returns>
    public bool IsValid(JsonElement value)
    {
        return IsValid(m_root, value);
    }

    /// <summary>Whether a value is valid by a part of the schema.</summary>
    /// <param name="schema">The part: an object of keywords, or true or false.</param>
    /// <param name="value">The value.</param>
    /// <returns>True when every keyword of the part holds for the value.</returns>
    /// <exception cref="NotSupportedException">The schema uses a keyword this check does not know.</exception>
    public bool IsValid(JsonElement schema, JsonElement value)
    {
        if (schema.ValueKind is JsonValueKind.True or JsonValueKind.False)
            return schema.ValueKind == JsonValueKind.True;

        foreach (var keyword in schema.EnumerateObject())
        {
            if (!ANNOTATIONS.Contains(keyword.Name) && !KEYWORDS.Contains(keyword.Name))
                throw new NotSupportedException($"the schema uses '{keyword.Name}', which this check does not know");

            // "then" and "else" are read with their "if".
            if (!ANNOTATIONS.Contains(keyword.Name) && keyword.Name is not ("then" or "else") && !Holds(schema, keyword, value))
                return false;
        }

        return true;
    }

    #endregion

    #region Tools

    private bool Holds(JsonElement schema, JsonProperty keyword, JsonElement value)
    {
        var rule = keyword.Value;
        switch (keyword.Name)
        {
            case "$ref":
                return IsValid(Resolve(rule.GetString()!), value);
            case "type":
                return rule.ValueKind == JsonValueKind.Array ? rule.EnumerateArray().Any(type => IsOfType(type.GetString()!, value)) : IsOfType(rule.GetString()!, value);
            case "enum":
                return rule.EnumerateArray().Any(allowed => AreEqual(allowed, value));
            case "const":
                return AreEqual(rule, value);
            case "allOf":
                return rule.EnumerateArray().All(part => IsValid(part, value));
            case "anyOf":
                return rule.EnumerateArray().Any(part => IsValid(part, value));
            case "oneOf":
                return rule.EnumerateArray().Count(part => IsValid(part, value)) == 1;
            case "not":
                return !IsValid(rule, value);
            case "if":
                if (IsValid(rule, value))
                    return !schema.TryGetProperty("then", out var then) || IsValid(then, value);

                return !schema.TryGetProperty("else", out var otherwise) || IsValid(otherwise, value);
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => HoldsForString(keyword, value.GetString()!),
            JsonValueKind.Number => HoldsForNumber(keyword, value),
            JsonValueKind.Array => HoldsForArray(keyword, value),
            JsonValueKind.Object => HoldsForObject(schema, keyword, value),
            _ => true
        };
    }

    private JsonElement Resolve(string reference)
    {
        if (!reference.StartsWith(DEFS, StringComparison.Ordinal))
            throw new NotSupportedException($"the schema refers to '{reference}', which this check does not resolve");

        return m_root.GetProperty("$defs").GetProperty(reference[DEFS.Length..]);
    }

    private static bool HoldsForString(JsonProperty keyword, string text)
    {
        return keyword.Name switch
        {
            // A schema's "$" is the end of the text; this library's is also the place before a last line feed.
            "pattern" => Regex.IsMatch(text, keyword.Value.GetString()!.Replace("$", "\\z", StringComparison.Ordinal), RegexOptions.CultureInvariant),
            "minLength" => text.EnumerateRunes().Count() >= keyword.Value.GetInt32(),
            "maxLength" => text.EnumerateRunes().Count() <= keyword.Value.GetInt32(),
            _ => true
        };
    }

    private static bool HoldsForNumber(JsonProperty keyword, JsonElement value)
    {
        var number = double.Parse(value.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture);
        return keyword.Name switch
        {
            "minimum" => number >= keyword.Value.GetDouble(),
            "maximum" => number <= keyword.Value.GetDouble(),
            _ => true
        };
    }

    private bool HoldsForArray(JsonProperty keyword, JsonElement value)
    {
        var items = value.EnumerateArray().ToList();
        return keyword.Name switch
        {
            "minItems" => items.Count >= keyword.Value.GetInt32(),
            "maxItems" => items.Count <= keyword.Value.GetInt32(),
            "items" => items.All(item => IsValid(keyword.Value, item)),
            "uniqueItems" => !keyword.Value.GetBoolean() || items.Select(item => item.GetRawText()).Distinct(StringComparer.Ordinal).Count() == items.Count,
            _ => true
        };
    }

    private bool HoldsForObject(JsonElement schema, JsonProperty keyword, JsonElement value)
    {
        switch (keyword.Name)
        {
            case "required":
                return keyword.Value.EnumerateArray().All(name => value.TryGetProperty(name.GetString()!, out _));
            case "maxProperties":
                return value.EnumerateObject().Count() <= keyword.Value.GetInt32();
            case "properties":
                return keyword.Value.EnumerateObject().All(property => !value.TryGetProperty(property.Name, out var member) || IsValid(property.Value, member));
            case "additionalProperties":
                var listed = schema.TryGetProperty("properties", out var properties) ? properties : default;
                return value.EnumerateObject()
                    .Where(member => listed.ValueKind != JsonValueKind.Object || !listed.TryGetProperty(member.Name, out _))
                    .All(member => IsValid(keyword.Value, member.Value));
            default:
                return true;
        }
    }

    private static bool IsOfType(string type, JsonElement value)
    {
        return type switch
        {
            "object" => value.ValueKind == JsonValueKind.Object,
            "array" => value.ValueKind == JsonValueKind.Array,
            "string" => value.ValueKind == JsonValueKind.String,
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "null" => value.ValueKind == JsonValueKind.Null,
            "number" => value.ValueKind == JsonValueKind.Number,
            "integer" => value.ValueKind == JsonValueKind.Number && IsWhole(value),
            _ => throw new NotSupportedException($"the schema uses the type '{type}', which this check does not know")
        };
    }

    /// <summary>A number without a fractional part, however it is written: 2, 2.0, 1e2.</summary>
    private static bool IsWhole(JsonElement value)
    {
        if (decimal.TryParse(value.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture, out var exact))
            return exact == decimal.Truncate(exact);

        var number = double.Parse(value.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture);
        return !double.IsFinite(number) || number == Math.Truncate(number);
    }

    private static bool AreEqual(JsonElement left, JsonElement right)
    {
        if (left.ValueKind != right.ValueKind)
            return false;

        return left.ValueKind == JsonValueKind.String
            ? string.Equals(left.GetString(), right.GetString(), StringComparison.Ordinal)
            : string.Equals(left.GetRawText(), right.GetRawText(), StringComparison.Ordinal);
    }

    #endregion
}
