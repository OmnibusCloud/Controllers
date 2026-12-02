using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace OutWit.Controller.AI.Proof.Tests.Confirm.Real;

/// <summary>
/// Exports made wrong on purpose, for the drills of a confirmation: a theorem whose proof is
/// replaced by its own statement (a term of another type: the structure, the statement and the
/// axioms still pass, and only a kernel refuses it), and an export cut in half.
/// </summary>
internal static partial class ProofConfirmMutation
{
    #region Functions

    /// <summary>
    /// The export with the theorem's value replaced by the theorem's type: every index stays bound
    /// before it is used, the statement and the axioms are what they were, and a kernel finds a
    /// proof of another type.
    /// </summary>
    /// <param name="export">The export's bytes.</param>
    /// <param name="theorem">The theorem, by its full name.</param>
    /// <returns>The bytes of the export made wrong.</returns>
    public static byte[] ProofIsItsStatement(byte[] export, string theorem)
    {
        var lines = Encoding.UTF8.GetString(export).Split('\n');
        var names = new Dictionary<long, string> { [0] = "" };
        var target = -1;
        long type = -1;
        for (var line = 0; line < lines.Length; line++)
        {
            if (lines[line].Length == 0)
                continue;

            using var document = JsonDocument.Parse(lines[line]);
            var root = document.RootElement;
            if (root.TryGetProperty("in", out var index))
                names[index.GetInt64()] = Name(root, names);
            else if (root.TryGetProperty("thm", out var declaration) && names.GetValueOrDefault(declaration.GetProperty("name").GetInt64()) == theorem)
                (target, type) = (line, declaration.GetProperty("type").GetInt64());
        }

        Assert.That(target, Is.GreaterThanOrEqualTo(0), $"the export declares {theorem}");
        lines[target] = VALUE().Replace(lines[target], $"\"value\":{type}}}}}");
        return Encoding.UTF8.GetBytes(string.Join('\n', lines));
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

    #endregion
}
