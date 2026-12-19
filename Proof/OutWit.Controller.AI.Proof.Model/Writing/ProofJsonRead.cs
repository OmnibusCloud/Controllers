using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// How the validator reads a document it did not write: by a path of member names, a member that
/// is missing or of another kind being no value, never an exception. A document may come from
/// anywhere, so nothing here assumes its shape.
/// </summary>
internal static class ProofJsonRead
{
    #region Functions

    /// <summary>The element at a path of member names; null when a member is missing or its parent is no object.</summary>
    public static JsonElement? At(JsonElement root, params string[] path)
    {
        var current = root;
        foreach (var name in path)
        {
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(name, out var next))
                return null;

            current = next;
        }

        return current;
    }

    /// <summary>The text at a path; null when it is no text.</summary>
    public static string? Text(JsonElement root, params string[] path)
    {
        return At(root, path) is { ValueKind: JsonValueKind.String } element ? element.GetString() : null;
    }

    /// <summary>The whole number at a path; null when it is no whole number.</summary>
    public static long? Number(JsonElement root, params string[] path)
    {
        return At(root, path) is { ValueKind: JsonValueKind.Number } element && element.TryGetInt64(out var number) ? number : null;
    }

    /// <summary>The number at a path, whole or not; null when it is no number.</summary>
    public static double? Real(JsonElement root, params string[] path)
    {
        return At(root, path) is { ValueKind: JsonValueKind.Number } element && element.TryGetDouble(out var number) ? number : null;
    }

    /// <summary>The flag at a path; null when it is no flag.</summary>
    public static bool? Flag(JsonElement root, params string[] path)
    {
        return At(root, path) switch
        {
            { ValueKind: JsonValueKind.True } => true,
            { ValueKind: JsonValueKind.False } => false,
            _ => null
        };
    }

    /// <summary>The items of the list at a path; none when it is no list.</summary>
    public static IReadOnlyList<JsonElement> Items(JsonElement root, params string[] path)
    {
        return At(root, path) is { ValueKind: JsonValueKind.Array } element ? [.. element.EnumerateArray()] : [];
    }

    /// <summary>The texts of the list at a path, in order; an item that is no text is left out.</summary>
    public static IReadOnlyList<string> Texts(JsonElement root, params string[] path)
    {
        return [.. Items(root, path).Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!)];
    }

    /// <summary>The counts of the object at a path, by member name; a member that is no whole number is left out.</summary>
    public static Dictionary<string, long> Counts(JsonElement root, params string[] path)
    {
        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        if (At(root, path) is not { ValueKind: JsonValueKind.Object } element)
            return counts;

        foreach (var member in element.EnumerateObject())
        {
            if (member.Value.ValueKind == JsonValueKind.Number && member.Value.TryGetInt64(out var count))
                counts[member.Name] = count;
        }

        return counts;
    }

    /// <summary>The raw JSON at a path; null when it is missing.</summary>
    public static string? Raw(JsonElement root, params string[] path)
    {
        return At(root, path)?.GetRawText();
    }

    #endregion
}
