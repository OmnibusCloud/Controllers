using System.Globalization;
using System.Text.Json;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// Reads members of a document as they are, for what the tool prints: a member that is missing or
/// of another kind is said as <c>?</c>, never an exception. The documents were held to their
/// schemas before they are read here; a document that does not hold is still printed as far as it
/// can be read.
/// </summary>
internal static class VisionLiveJson
{
    #region Constants

    /// <summary>What a member that cannot be read is printed as.</summary>
    public const string UNKNOWN = "?";

    private const int SHOWN_CHARACTERS = 120;

    #endregion

    #region Functions

    /// <summary>A member by its path of names; an undefined element when one of them is missing.</summary>
    /// <param name="element">Where the path starts.</param>
    /// <param name="names">The names, outermost first.</param>
    /// <returns>The member.</returns>
    public static JsonElement At(JsonElement element, params string[] names)
    {
        var current = element;
        foreach (var name in names)
        {
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(name, out current))
                return default;
        }

        return current;
    }

    /// <summary>A member as text: a string as it is, a number or a word as JSON writes it, <c>null</c>, or <see cref="UNKNOWN"/>.</summary>
    /// <param name="element">Where the path starts.</param>
    /// <param name="names">The names, outermost first.</param>
    /// <returns>The text.</returns>
    public static string Text(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? "",
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => value.GetRawText(),
            JsonValueKind.Null => "null",
            _ => UNKNOWN
        };
    }

    /// <summary>A member as a whole number; 0 when it is none.</summary>
    /// <param name="element">Where the path starts.</param>
    /// <param name="names">The names, outermost first.</param>
    /// <returns>The number.</returns>
    public static long Number(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : 0;
    }

    /// <summary>The strings of an array member; none when it is no array.</summary>
    /// <param name="element">Where the path starts.</param>
    /// <param name="names">The names, outermost first.</param>
    /// <returns>The strings, others as JSON writes them.</returns>
    public static IReadOnlyList<string> Strings(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        return value.ValueKind == JsonValueKind.Array
            ? [.. value.EnumerateArray().Select(item => item.ValueKind == JsonValueKind.String ? item.GetString() ?? "" : item.GetRawText())]
            : [];
    }

    /// <summary>An object of counts (<c>{"accepted": 3, "rejected": 1}</c>) in one line; <c>-</c> for none.</summary>
    /// <param name="element">Where the path starts.</param>
    /// <param name="names">The names, outermost first.</param>
    /// <returns>The line.</returns>
    public static string Counts(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        if (value.ValueKind != JsonValueKind.Object)
            return UNKNOWN;

        var counts = value.EnumerateObject().Select(member => $"{member.Name} {Scalar(member.Value)}").ToList();
        return counts.Count == 0 ? "-" : string.Join(", ", counts);
    }

    /// <summary>A file of one JSON document, read whole; null when it is not there or no JSON.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The document's root, which outlives the document.</returns>
    public static JsonElement? Read(string path)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(path));
            return document.RootElement.Clone();
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The rows of a JSON lines file, read one at a time; a blank line is skipped.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The rows, each outliving its document.</returns>
    /// <exception cref="JsonException">A line is not one JSON value.</exception>
    public static IEnumerable<JsonElement> Rows(string path)
    {
        foreach (var line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            using var document = JsonDocument.Parse(line);
            yield return document.RootElement.Clone();
        }
    }

    /// <summary>A member's JSON as it was written; empty when there is none.</summary>
    /// <param name="element">The member.</param>
    /// <returns>Its text.</returns>
    public static string GetRawTextOrEmpty(this JsonElement element)
    {
        return element.ValueKind == JsonValueKind.Undefined ? "" : element.GetRawText();
    }

    /// <summary>A value of a count: a number, a word, or what JSON writes of anything else, cut short.</summary>
    private static string Scalar(JsonElement value)
    {
        var text = value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetInt64(out var whole) ? whole.ToString(CultureInfo.InvariantCulture) : value.GetRawText(),
            JsonValueKind.String => value.GetString() ?? "",
            _ => value.GetRawText()
        };

        return text.Length <= SHOWN_CHARACTERS ? text : text[..SHOWN_CHARACTERS] + "...";
    }

    #endregion
}
