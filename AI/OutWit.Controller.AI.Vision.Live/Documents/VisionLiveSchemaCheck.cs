using System.Globalization;
using System.Text.Json;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// One check of a value by a <see cref="VisionLiveSchema"/>: what is wrong is said with the JSON path
/// of its place, the first faults of a value at most. A branch that is only asked whether it holds
/// (the parts of <c>anyOf</c>, <c>oneOf</c> and <c>not</c>, an <c>if</c>) says nothing of its own.
/// </summary>
internal sealed class VisionLiveSchemaCheck
{
    #region Constants

    private const int SHOWN_CHARACTERS = 48;

    #endregion

    #region Fields

    private readonly VisionLiveSchema m_schema;
    private readonly List<string>? m_errors;
    private readonly int m_max;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a check.
    /// </summary>
    /// <param name="schema">The schema whose references and patterns the parts use.</param>
    /// <param name="errors">Where the faults go; null for a check that only asks whether a value holds.</param>
    /// <param name="max">The most faults said.</param>
    public VisionLiveSchemaCheck(VisionLiveSchema schema, List<string>? errors, int max)
    {
        m_schema = schema;
        m_errors = errors;
        m_max = max;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Holds a value to a part of the schema.
    /// </summary>
    /// <param name="schema">The part.</param>
    /// <param name="value">The value.</param>
    /// <param name="path">The value's JSON path.</param>
    /// <param name="depth">How deep the check is.</param>
    /// <returns>True when the value holds.</returns>
    public bool Holds(JsonElement schema, JsonElement value, string path, int depth)
    {
        if (depth > VisionLiveSchema.MAX_DEPTH)
            return Fail(path, "is deeper than the check goes");

        if (schema.ValueKind == JsonValueKind.True)
            return true;

        if (schema.ValueKind == JsonValueKind.False)
            return Fail(path, "is not allowed here");

        // A value of the wrong type is said once: the other keywords would only repeat it.
        if (schema.TryGetProperty("type", out var type) && !IsOfType(type, value))
            return Fail(path, $"is {KindOf(value)}, not {Shown(type)}");

        var holds = true;
        foreach (var keyword in schema.EnumerateObject())
        {
            if (m_errors != null && m_errors.Count >= m_max)
                return false;

            holds &= HoldsKeyword(schema, keyword, value, path, depth);
        }

        return holds;
    }

    #endregion

    #region Tools

    private bool HoldsKeyword(JsonElement schema, JsonProperty keyword, JsonElement value, string path, int depth)
    {
        var rule = keyword.Value;
        switch (keyword.Name)
        {
            case "$ref":
                return Holds(m_schema.Resolve(rule.GetString() ?? ""), value, path, depth + 1);
            case "enum":
                return rule.EnumerateArray().Any(allowed => AreEqual(allowed, value)) || Fail(path, $"is {Shown(value)}, none of {Shown(rule)}");
            case "const":
                return AreEqual(rule, value) || Fail(path, $"is {Shown(value)}, not {Shown(rule)}");
            case "allOf":
                var all = true;
                foreach (var part in rule.EnumerateArray())
                    all &= Holds(part, value, path, depth + 1);
                return all;
            case "anyOf":
                return rule.EnumerateArray().Any(part => Quietly(part, value, depth)) || Fail(path, $"holds to none of the {rule.GetArrayLength()} shapes it may have");
            case "oneOf":
                var matched = rule.EnumerateArray().Count(part => Quietly(part, value, depth));
                return matched == 1 || Fail(path, $"holds to {matched} of the {rule.GetArrayLength()} shapes, where it must hold to one");
            case "not":
                return !Quietly(rule, value, depth) || Fail(path, "has a shape it may not have");
            case "if":
                var branch = Quietly(rule, value, depth) ? "then" : "else";
                return !schema.TryGetProperty(branch, out var chosen) || Holds(chosen, value, path, depth + 1);
            default:
                return value.ValueKind switch
                {
                    JsonValueKind.String => HoldsForString(keyword, value.GetString() ?? "", path),
                    JsonValueKind.Number => HoldsForNumber(keyword, value, path),
                    JsonValueKind.Array => HoldsForArray(keyword, value, path, depth),
                    JsonValueKind.Object => HoldsForObject(schema, keyword, value, path, depth),
                    _ => true
                };
        }
    }

    /// <summary>Whether a value holds to a part, saying nothing of it.</summary>
    private bool Quietly(JsonElement schema, JsonElement value, int depth)
    {
        return new VisionLiveSchemaCheck(m_schema, null, m_max).Holds(schema, value, "$", depth + 1);
    }

    private bool HoldsForString(JsonProperty keyword, string text, string path)
    {
        switch (keyword.Name)
        {
            case "minLength":
                return text.EnumerateRunes().Count() >= keyword.Value.GetInt32() || Fail(path, $"is shorter than {keyword.Value.GetInt32()} characters");
            case "maxLength":
                return text.EnumerateRunes().Count() <= keyword.Value.GetInt32() || Fail(path, $"is longer than {keyword.Value.GetInt32()} characters");
            case "pattern":
                var pattern = keyword.Value.GetString() ?? "";
                return m_schema.Pattern(pattern).IsMatch(text) || Fail(path, $"is {Shorten(text)}, which does not match {pattern}");
            default:
                return true;
        }
    }

    private bool HoldsForNumber(JsonProperty keyword, JsonElement value, string path)
    {
        return keyword.Name switch
        {
            "minimum" => Compare(value, keyword.Value) >= 0 || Fail(path, $"is {value.GetRawText()}, below {keyword.Value.GetRawText()}"),
            "maximum" => Compare(value, keyword.Value) <= 0 || Fail(path, $"is {value.GetRawText()}, above {keyword.Value.GetRawText()}"),
            _ => true
        };
    }

    private bool HoldsForArray(JsonProperty keyword, JsonElement value, string path, int depth)
    {
        var count = value.GetArrayLength();
        switch (keyword.Name)
        {
            case "minItems":
                return count >= keyword.Value.GetInt32() || Fail(path, $"has {count} item(s), fewer than {keyword.Value.GetInt32()}");
            case "maxItems":
                return count <= keyword.Value.GetInt32() || Fail(path, $"has {count} item(s), more than {keyword.Value.GetInt32()}");
            case "uniqueItems":
                var distinct = value.EnumerateArray().Select(item => item.GetRawText()).Distinct(StringComparer.Ordinal).Count();
                return !keyword.Value.GetBoolean() || distinct == count || Fail(path, "holds an item twice");
            case "items":
                var holds = true;
                var index = 0;
                foreach (var item in value.EnumerateArray())
                    holds &= Holds(keyword.Value, item, $"{path}[{index++}]", depth + 1);
                return holds;
            default:
                return true;
        }
    }

    private bool HoldsForObject(JsonElement schema, JsonProperty keyword, JsonElement value, string path, int depth)
    {
        var holds = true;
        switch (keyword.Name)
        {
            case "required":
                foreach (var name in keyword.Value.EnumerateArray().Select(name => name.GetString() ?? ""))
                {
                    if (!value.TryGetProperty(name, out _))
                        holds = Fail(path, $"lacks '{name}'");
                }

                return holds;
            case "maxProperties":
                var members = value.EnumerateObject().Count();
                return members <= keyword.Value.GetInt32() || Fail(path, $"has {members} members, more than {keyword.Value.GetInt32()}");
            case "properties":
                foreach (var property in keyword.Value.EnumerateObject())
                {
                    if (value.TryGetProperty(property.Name, out var member))
                        holds &= Holds(property.Value, member, $"{path}.{property.Name}", depth + 1);
                }

                return holds;
            case "additionalProperties":
                var listed = schema.TryGetProperty("properties", out var properties) ? properties : default;
                foreach (var member in value.EnumerateObject())
                {
                    if (listed.ValueKind == JsonValueKind.Object && listed.TryGetProperty(member.Name, out _))
                        continue;

                    holds &= keyword.Value.ValueKind == JsonValueKind.False
                        ? Fail(path, $"has '{Shorten(member.Name)}', which is no field of it")
                        : Holds(keyword.Value, member.Value, $"{path}.{member.Name}", depth + 1);
                }

                return holds;
            default:
                return true;
        }
    }

    private bool Fail(string path, string sentence)
    {
        if (m_errors != null && m_errors.Count < m_max)
            m_errors.Add($"{path}: {sentence}");

        return false;
    }

    private static bool IsOfType(JsonElement type, JsonElement value)
    {
        return type.ValueKind == JsonValueKind.Array
            ? type.EnumerateArray().Any(one => IsOfType(one.GetString() ?? "", value))
            : IsOfType(type.GetString() ?? "", value);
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
            _ => false
        };
    }

    /// <summary>A number without a fractional part, however it is written: 2, 2.0, 1e2.</summary>
    private static bool IsWhole(JsonElement value)
    {
        if (decimal.TryParse(value.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture, out var exact))
            return exact == decimal.Truncate(exact);

        var number = double.Parse(value.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture);
        return double.IsFinite(number) && number == Math.Truncate(number);
    }

    private static int Compare(JsonElement left, JsonElement right)
    {
        if (decimal.TryParse(left.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture, out var a)
            && decimal.TryParse(right.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture, out var b))
            return a.CompareTo(b);

        return double.Parse(left.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture)
            .CompareTo(double.Parse(right.GetRawText(), NumberStyles.Float, CultureInfo.InvariantCulture));
    }

    private static bool AreEqual(JsonElement left, JsonElement right)
    {
        if (left.ValueKind == JsonValueKind.Number && right.ValueKind == JsonValueKind.Number)
            return Compare(left, right) == 0;

        if (left.ValueKind != right.ValueKind)
            return false;

        return left.ValueKind == JsonValueKind.String
            ? string.Equals(left.GetString(), right.GetString(), StringComparison.Ordinal)
            : string.Equals(left.GetRawText(), right.GetRawText(), StringComparison.Ordinal);
    }

    private static string KindOf(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Object => "an object",
            JsonValueKind.Array => "an array",
            JsonValueKind.String => "a string",
            JsonValueKind.Number => "a number",
            JsonValueKind.True or JsonValueKind.False => "a boolean",
            JsonValueKind.Null => "null",
            _ => "nothing"
        };
    }

    private static string Shown(JsonElement value)
    {
        return Shorten(value.GetRawText());
    }

    private static string Shorten(string text)
    {
        return text.Length <= SHOWN_CHARACTERS ? text : text[..SHOWN_CHARACTERS] + "...";
    }

    #endregion
}
