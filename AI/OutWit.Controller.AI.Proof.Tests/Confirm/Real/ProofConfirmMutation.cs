using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OutWit.Controller.AI.Proof.Tests.Confirm.Real;

/// <summary>
/// Exports made wrong on purpose, for the drills of a confirmation. Every change but the cut keeps
/// the export as its exporter writes one: whole lines, every index bound before it is used, the
/// keys in their order. What is wrong is what the declarations say.
/// </summary>
internal static partial class ProofConfirmMutation
{
    #region Constants

    private static readonly string[] KINDS = ["thm", "def", "axiom", "opaque", "quot"];
    private static readonly string[] BLOCK = ["types", "ctors", "recs"];

    #endregion

    #region Functions

    /// <summary>
    /// The theorem's proof replaced by its own statement, a term of another type: the statement and
    /// the axioms are what they were, and only a kernel refuses it.
    /// </summary>
    /// <param name="export">The export's bytes.</param>
    /// <param name="theorem">The theorem, by its full name.</param>
    /// <returns>The bytes of the export made wrong.</returns>
    public static byte[] ProofIsItsStatement(byte[] export, string theorem)
    {
        return Changed(export, theorem, line =>
        {
            using var document = JsonDocument.Parse(line);
            var type = document.RootElement.GetProperty("thm").GetProperty("type").GetInt64();
            return VALUE().Replace(line, $"\"value\":{type}}}}}");
        });
    }

    /// <summary>The theorem declared as an axiom of the same statement.</summary>
    /// <param name="export">The export's bytes.</param>
    /// <param name="theorem">The theorem, by its full name.</param>
    /// <returns>The bytes of the export made wrong.</returns>
    public static byte[] TheoremIsAnAxiom(byte[] export, string theorem)
    {
        return Changed(export, theorem, line =>
        {
            using var document = JsonDocument.Parse(line);
            var declaration = document.RootElement.GetProperty("thm");
            return $"{{\"axiom\":{{\"isUnsafe\":false,\"levelParams\":{declaration.GetProperty("levelParams").GetRawText()},"
                + $"\"name\":{declaration.GetProperty("name").GetRawText()},\"type\":{declaration.GetProperty("type").GetRawText()}}}}}";
        });
    }

    /// <summary>A definition with other reducibility hints: another constant, which a kernel accepts as it did the first.</summary>
    /// <param name="export">The export's bytes.</param>
    /// <param name="definition">The definition, by its full name.</param>
    /// <returns>The bytes of the export made wrong.</returns>
    public static byte[] OtherHints(byte[] export, string definition)
    {
        return Changed(export, definition, line =>
        {
            var hints = HINTS().Match(line);
            Assert.That(hints.Success, Is.True, $"{definition} is a definition with hints");
            return line.Replace(hints.Value, hints.Value == "\"hints\":\"opaque\"" ? "\"hints\":\"abbrev\"" : "\"hints\":\"opaque\"", StringComparison.Ordinal);
        });
    }

    /// <summary>The export without the line that declares a constant.</summary>
    /// <param name="export">The export's bytes.</param>
    /// <param name="constant">The constant, by its full name.</param>
    /// <returns>The bytes of the export made wrong.</returns>
    public static byte[] Without(byte[] export, string constant)
    {
        return Changed(export, constant, _ => null);
    }

    /// <summary>The first half of an export's bytes: its last line cut inside.</summary>
    /// <param name="export">The export's bytes.</param>
    /// <returns>The half.</returns>
    public static byte[] Cut(byte[] export)
    {
        return export[..(export.Length / 2)];
    }

    #endregion

    #region Tools

    /// <summary>The export with the line that declares a constant changed, or left out where the change gives none.</summary>
    private static byte[] Changed(byte[] export, string constant, Func<string, string?> change)
    {
        var lines = Encoding.UTF8.GetString(export).Split('\n').ToList();
        var at = LineOf(lines, constant);
        Assert.That(at, Is.GreaterThanOrEqualTo(0), $"the export declares {constant}");

        var changed = change(lines[at]);
        Assert.That(changed, Is.Not.EqualTo(lines[at]), $"the line of {constant} is another one");
        if (changed == null)
            lines.RemoveAt(at);
        else
            lines[at] = changed;

        return Encoding.UTF8.GetBytes(string.Join('\n', lines));
    }

    /// <summary>The line that declares a constant, its name resolved by the names the export binds; -1 when there is none.</summary>
    private static int LineOf(List<string> lines, string constant)
    {
        var names = new Dictionary<long, string> { [0] = "" };
        for (var line = 0; line < lines.Count; line++)
        {
            if (lines[line].Length == 0)
                continue;

            using var document = JsonDocument.Parse(lines[line]);
            var root = document.RootElement;
            if (root.TryGetProperty("in", out var index))
                names[index.GetInt64()] = Name(root, names);
            else if (Declared(root).Any(name => names.GetValueOrDefault(name) == constant))
                return line;
        }

        return -1;
    }

    /// <summary>The names a line declares constants under, by their indices; none for an entry.</summary>
    private static IEnumerable<long> Declared(JsonElement root)
    {
        foreach (var kind in KINDS)
        {
            if (root.TryGetProperty(kind, out var declaration) && declaration.ValueKind == JsonValueKind.Object && declaration.TryGetProperty("name", out var name))
                return [name.GetInt64()];
        }

        return root.TryGetProperty("inductive", out var block)
            ? [.. BLOCK.SelectMany(part => block.GetProperty(part).EnumerateArray()).Select(member => member.GetProperty("name").GetInt64())]
            : [];
    }

    /// <summary>A name entry's full name: its prefix's, a dot, its part.</summary>
    private static string Name(JsonElement root, Dictionary<long, string> names)
    {
        var (body, part) = root.TryGetProperty("str", out var text)
            ? (text, text.GetProperty("str").GetString()!)
            : (root.GetProperty("num"), root.GetProperty("num").GetProperty("i").GetRawText());
        var prefix = names.GetValueOrDefault(body.GetProperty("pre").GetInt64()) ?? "";
        return prefix.Length == 0 ? part : prefix + "." + part;
    }

    [GeneratedRegex("\"value\":[0-9]+}}$")]
    private static partial Regex VALUE();

    [GeneratedRegex("\"hints\":(\\{\"regular\":[0-9]+\\}|\"[a-z]+\")")]
    private static partial Regex HINTS();

    #endregion
}
