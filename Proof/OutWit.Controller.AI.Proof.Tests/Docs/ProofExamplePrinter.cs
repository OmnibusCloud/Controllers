using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Tests.Docs;

/// <summary>
/// Writes what the code gives as the application page shows it: a JSON document indented for
/// reading, an object a member a line, and a list of scalars or a small object of scalars on one
/// line, quotes and letters as they are. The page's examples are held to what this writes of the
/// code's own output, so the values are the code's and only the layout is the page's.
/// </summary>
internal static class ProofExamplePrinter
{
    #region Constants

    private const string INDENT = "  ";

    /// <summary>The longest object of scalars written on one line.</summary>
    private const int INLINE_CHARACTERS = 96;

    private static readonly JsonSerializerOptions TEXT = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    #endregion

    #region Functions

    /// <summary>A JSON document indented for reading.</summary>
    /// <param name="json">The document's text.</param>
    /// <returns>The text the page shows.</returns>
    public static string Document(string json)
    {
        using var document = JsonDocument.Parse(json);
        var builder = new StringBuilder();
        Write(builder, document.RootElement, "");
        return builder.ToString();
    }

    #endregion

    #region Tools

    private static void Write(StringBuilder builder, JsonElement element, string indent)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                WriteObject(builder, element, indent);
                return;
            case JsonValueKind.Array:
                WriteArray(builder, element, indent);
                return;
            default:
                builder.Append(Scalar(element));
                return;
        }
    }

    private static void WriteObject(StringBuilder builder, JsonElement element, string indent)
    {
        var members = element.EnumerateObject().ToList();
        if (members.Count == 0)
        {
            builder.Append("{}");
            return;
        }

        // A small object of scalars reads best on one line: a count, a cap, a record of a list.
        var inline = "{" + string.Join(", ", members.Select(member => $"{JsonSerializer.Serialize(member.Name, TEXT)}: {Scalar(member.Value)}")) + "}";
        if (members.All(member => member.Value.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array)) && inline.Length <= INLINE_CHARACTERS)
        {
            builder.Append(inline);
            return;
        }

        builder.Append("{\n");
        for (var index = 0; index < members.Count; index++)
        {
            builder.Append(indent).Append(INDENT).Append(JsonSerializer.Serialize(members[index].Name, TEXT)).Append(": ");
            Write(builder, members[index].Value, indent + INDENT);
            builder.Append(index < members.Count - 1 ? ",\n" : "\n");
        }

        builder.Append(indent).Append('}');
    }

    private static void WriteArray(StringBuilder builder, JsonElement element, string indent)
    {
        var items = element.EnumerateArray().ToList();
        if (items.All(item => item.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array)))
        {
            builder.Append('[').Append(string.Join(", ", items.Select(Scalar))).Append(']');
            return;
        }

        builder.Append("[\n");
        for (var index = 0; index < items.Count; index++)
        {
            builder.Append(indent).Append(INDENT);
            Write(builder, items[index], indent + INDENT);
            builder.Append(index < items.Count - 1 ? ",\n" : "\n");
        }

        builder.Append(indent).Append(']');
    }

    private static string Scalar(JsonElement element)
    {
        return element.ValueKind == JsonValueKind.String ? JsonSerializer.Serialize(element.GetString(), TEXT) : element.GetRawText();
    }

    #endregion
}
