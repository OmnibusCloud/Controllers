using System.Text.Json;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// How the validator reads a document: a member by its path of names, never an exception. A member that is
/// missing or of another kind reads as an undefined element, a text of <see cref="UNKNOWN"/>, a number of 0 or
/// NaN, or no strings, so that a rule that reads it finds that it does not hold.
/// </summary>
internal static class VisionJsonRead
{
    #region Constants

    /// <summary>The text of a member that is missing or neither a string, a number, a word nor null.</summary>
    public const string UNKNOWN = "?";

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

    /// <summary>A member as text when it is a string; null otherwise.</summary>
    /// <param name="element">Where the path starts.</param>
    /// <param name="names">The names, outermost first.</param>
    /// <returns>The text.</returns>
    public static string? String(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    /// <summary>A member as a whole number; 0 when it is none.</summary>
    /// <param name="element">Where the path starts.</param>
    /// <param name="names">The names, outermost first.</param>
    /// <returns>The number.</returns>
    public static long Number(JsonElement element, params string[] names)
    {
        return Nullable(element, names) ?? 0;
    }

    /// <summary>A member as a whole number; null when it is none.</summary>
    /// <param name="element">Where the path starts.</param>
    /// <param name="names">The names, outermost first.</param>
    /// <returns>The number.</returns>
    public static long? Nullable(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : null;
    }

    /// <summary>A member as a number; NaN when it is none.</summary>
    /// <param name="element">Where the path starts.</param>
    /// <param name="names">The names, outermost first.</param>
    /// <returns>The number.</returns>
    public static double Real(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        return value.ValueKind == JsonValueKind.Number ? value.GetDouble() : double.NaN;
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

    /// <summary>The items of an array member; none when it is no array.</summary>
    /// <param name="element">Where the path starts.</param>
    /// <param name="names">The names, outermost first.</param>
    /// <returns>The items.</returns>
    public static IReadOnlyList<JsonElement> Items(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        return value.ValueKind == JsonValueKind.Array ? [.. value.EnumerateArray()] : [];
    }

    /// <summary>The whole numbers of an array member; none when it is no array.</summary>
    /// <param name="element">Where the path starts.</param>
    /// <param name="names">The names, outermost first.</param>
    /// <returns>The numbers; an item that is none reads as 0.</returns>
    public static IReadOnlyList<long> Numbers(JsonElement element, params string[] names)
    {
        return [.. Items(element, names).Select(item => item.ValueKind == JsonValueKind.Number && item.TryGetInt64(out var number) ? number : 0)];
    }

    /// <summary>A member as JSON writes it; empty when it is missing.</summary>
    /// <param name="element">Where the path starts.</param>
    /// <param name="names">The names, outermost first.</param>
    /// <returns>The JSON.</returns>
    public static string Raw(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        return value.ValueKind == JsonValueKind.Undefined ? "" : value.GetRawText();
    }

    #endregion
}
