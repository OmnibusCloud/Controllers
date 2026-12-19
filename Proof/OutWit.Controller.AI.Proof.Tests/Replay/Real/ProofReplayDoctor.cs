using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using ZstdSharp;

namespace OutWit.Controller.AI.Proof.Tests.Replay.Real;

/// <summary>
/// Copies of a real export made wrong on purpose, read and written as streams (a kit's export is half
/// a gigabyte): a main theorem's statement replaced by <c>True</c> and its proof by <c>True.intro</c>; a
/// definition's reducibility hints changed (another constant, which a kernel accepts as it did the
/// first); a theorem removed; the export cut where its first main theorem starts; a theorem's proof
/// replaced by another theorem's; a number literal changed. Every copy but the cut keeps the export as
/// its exporter writes one: whole lines, every index bound before it is used, the keys in their order.
/// A copy is written plain.
/// </summary>
internal static class ProofReplayDoctor
{
    #region Constants

    private const int BUFFER = 1 << 20;
    private const string NAME_LINE = "{\"in\":";
    private const string CONST_LINE = "{\"const\":";

    private static readonly JsonSerializerOptions COMPACT = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly string[] DECLARATIONS = ["thm", "def", "axiom", "opaque"];

    #endregion

    #region Functions

    /// <summary>The size and the SHA-256 of an export, decompressed when its file is packed.</summary>
    /// <param name="path">The export's file: <c>.zst</c>, or plain.</param>
    /// <returns>The size and the digest of the export.</returns>
    public static (long Bytes, string Sha256) Measure(string path)
    {
        using var stream = Open(path);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BUFFER];
        long bytes = 0;
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            hash.AppendData(buffer, 0, read);
            bytes += read;
        }

        return (bytes, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    /// <summary>A main theorem's statement replaced by <c>True</c> and its proof by <c>True.intro</c>: a kernel accepts it.</summary>
    /// <param name="source">The export.</param>
    /// <param name="target">The copy's file.</param>
    /// <param name="theorem">The theorem.</param>
    public static void TrueStatement(string source, string target, string theorem)
    {
        var scan = Scan(source, [theorem], ["True", "True.intro"]);
        var appended = new List<string>();
        var next = (Names: (long)scan.Names.Count, Expressions: scan.Expressions);
        var truth = Constant(scan, "True", appended, ref next);
        var intro = Constant(scan, "True.intro", appended, ref next);
        Copy(source, target, scan.Lines[theorem], text =>
        {
            var node = JsonNode.Parse(text)!;
            node["thm"]!["type"] = truth;
            node["thm"]!["value"] = intro;
            return node.ToJsonString(COMPACT);
        }, appended, moveToEnd: appended.Count > 0);
    }

    /// <summary>A definition's reducibility hints changed: another constant, which a kernel accepts as it did the first.</summary>
    /// <param name="source">The export.</param>
    /// <param name="target">The copy's file.</param>
    /// <param name="definition">The definition.</param>
    public static void OtherHints(string source, string target, string definition)
    {
        var scan = Scan(source, [definition], []);
        Copy(source, target, scan.Lines[definition], text =>
        {
            var node = JsonNode.Parse(text)!;
            var declaration = node["def"]!;
            var hints = declaration["hints"]!;
            declaration["hints"] = hints is JsonObject regular && regular["regular"] is { } height
                ? new JsonObject { ["regular"] = height.GetValue<long>() + 1 }
                : hints.GetValue<string>() == "abbrev" ? new JsonObject { ["regular"] = 1 } : JsonValue.Create("abbrev");
            return node.ToJsonString(COMPACT);
        }, [], moveToEnd: false);
    }

    /// <summary>The export without the line that declares a theorem.</summary>
    /// <param name="source">The export.</param>
    /// <param name="target">The copy's file.</param>
    /// <param name="theorem">The theorem.</param>
    public static void Without(string source, string target, string theorem)
    {
        var scan = Scan(source, [theorem], []);
        Copy(source, target, scan.Lines[theorem], _ => null, [], moveToEnd: false);
    }

    /// <summary>The export cut where the line of a theorem starts: that theorem and everything after it are missing.</summary>
    /// <param name="source">The export.</param>
    /// <param name="target">The copy's file.</param>
    /// <param name="theorem">The theorem.</param>
    public static void CutBefore(string source, string target, string theorem)
    {
        var scan = Scan(source, [theorem], []);
        using var reader = new StreamReader(Open(source), new UTF8Encoding(false), false, BUFFER);
        using var writer = new StreamWriter(target, false, new UTF8Encoding(false), BUFFER) { NewLine = "\n" };
        var number = 0L;
        while (reader.ReadLine() is { } line && ++number < scan.Lines[theorem])
            writer.Write(line + "\n");
    }

    /// <summary>A theorem's proof replaced by another theorem's: a term of another type, which a kernel refuses.</summary>
    /// <param name="source">The export.</param>
    /// <param name="target">The copy's file.</param>
    /// <param name="theorem">The theorem whose proof is replaced.</param>
    /// <param name="other">The theorem whose proof it gets.</param>
    public static void OtherProof(string source, string target, string theorem, string other)
    {
        var scan = Scan(source, [theorem, other], []);
        var proof = JsonNode.Parse(scan.Texts[other])!["thm"]!["value"]!.GetValue<long>();
        Copy(source, target, scan.Lines[theorem], text =>
        {
            var node = JsonNode.Parse(text)!;
            node["thm"]!["value"] = proof;
            return node.ToJsonString(COMPACT);
        }, [], moveToEnd: false);
    }

    /// <summary>A number literal of the export changed, wherever its line stands.</summary>
    /// <param name="source">The export.</param>
    /// <param name="target">The copy's file.</param>
    /// <param name="digits">The literal's digits.</param>
    /// <param name="other">The digits it gets.</param>
    public static void OtherLiteral(string source, string target, string digits, string other)
    {
        var old = $"\"natVal\":\"{digits}\"";
        var changed = 0;
        using var reader = new StreamReader(Open(source), new UTF8Encoding(false), false, BUFFER);
        using var writer = new StreamWriter(target, false, new UTF8Encoding(false), BUFFER) { NewLine = "\n" };
        while (reader.ReadLine() is { } line)
        {
            if (line.Contains(old, StringComparison.Ordinal))
            {
                writer.Write(line.Replace(old, $"\"natVal\":\"{other}\"", StringComparison.Ordinal) + "\n");
                changed++;
            }
            else
                writer.Write(line + "\n");
        }

        Assert.That(changed, Is.EqualTo(1), $"the export holds the literal {digits} once");
    }

    #endregion

    #region Tools

    private static Stream Open(string path)
    {
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BUFFER);
        return path.EndsWith(".zst", StringComparison.Ordinal) ? new DecompressionStream(file) : file;
    }

    /// <summary>
    /// The names of an export by their indices, the line (from 1) and the text of each declaration
    /// asked for, the expressions that are constants asked for (without universe levels), and the count
    /// of expressions.
    /// </summary>
    private static ProofReplayScan Scan(string path, IReadOnlyCollection<string> declarations, IReadOnlyCollection<string> constants)
    {
        var scan = new ProofReplayScan();
        using var reader = new StreamReader(Open(path), new UTF8Encoding(false), false, BUFFER);
        var number = 0L;
        while (reader.ReadLine() is { } line)
        {
            number++;
            if (line.StartsWith(NAME_LINE, StringComparison.Ordinal))
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                var index = root.GetProperty("in").GetInt64();
                var (body, part) = root.TryGetProperty("str", out var text)
                    ? (text, text.GetProperty("str").GetString()!)
                    : (root.GetProperty("num"), root.GetProperty("num").GetProperty("i").GetRawText());
                var prefix = scan.Names.GetValueOrDefault(body.GetProperty("pre").GetInt64(), "");
                scan.Names[index] = prefix.Length == 0 ? part : prefix + "." + part;
                continue;
            }

            if (line.Contains("\"ie\":", StringComparison.Ordinal))
            {
                scan.Expressions++;
                if (constants.Count > 0 && line.StartsWith(CONST_LINE, StringComparison.Ordinal) && line.Contains("\"us\":[]", StringComparison.Ordinal))
                {
                    using var document = JsonDocument.Parse(line);
                    var name = scan.Names.GetValueOrDefault(document.RootElement.GetProperty("const").GetProperty("name").GetInt64(), "");
                    if (constants.Contains(name) && !scan.Constants.ContainsKey(name))
                        scan.Constants[name] = document.RootElement.GetProperty("ie").GetInt64();
                }

                continue;
            }

            foreach (var kind in DECLARATIONS)
            {
                if (!line.StartsWith("{\"" + kind + "\":", StringComparison.Ordinal))
                    continue;

                using var document = JsonDocument.Parse(line);
                var name = scan.Names.GetValueOrDefault(document.RootElement.GetProperty(kind).GetProperty("name").GetInt64(), "");
                if (declarations.Contains(name))
                {
                    scan.Lines[name] = number;
                    scan.Texts[name] = line;
                }
            }
        }

        foreach (var declaration in declarations)
            Assert.That(scan.Lines.ContainsKey(declaration), Is.True, $"the export declares {declaration}");

        return scan;
    }

    /// <summary>The expression of a constant without levels: the export's, or one appended with its name when it has none.</summary>
    private static long Constant(ProofReplayScan scan, string constant, List<string> appended, ref (long Names, long Expressions) next)
    {
        if (scan.Constants.TryGetValue(constant, out var found))
            return found;

        var name = scan.Names.FirstOrDefault(pair => pair.Value == constant).Key;
        if (!scan.Names.ContainsKey(name) || scan.Names[name] != constant)
        {
            var dot = constant.LastIndexOf('.');
            var prefix = dot < 0 ? 0 : scan.Names.First(pair => pair.Value == constant[..dot]).Key;
            name = next.Names++;
            appended.Add($"{{\"in\":{name},\"str\":{{\"pre\":{prefix},\"str\":\"{constant[(dot + 1)..]}\"}}}}");
        }

        var expression = next.Expressions++;
        appended.Add($"{{\"const\":{{\"name\":{name},\"us\":[]}},\"ie\":{expression}}}");
        return expression;
    }

    /// <summary>Copies an export with one line changed or left out, lines appended, and the changed line moved behind them when asked.</summary>
    private static void Copy(string source, string target, long changedLine, Func<string, string?> change, IReadOnlyList<string> appended, bool moveToEnd)
    {
        using var reader = new StreamReader(Open(source), new UTF8Encoding(false), false, BUFFER);
        using var writer = new StreamWriter(target, false, new UTF8Encoding(false), BUFFER) { NewLine = "\n" };
        var number = 0L;
        string? moved = null;
        while (reader.ReadLine() is { } line)
        {
            if (++number != changedLine)
            {
                writer.Write(line + "\n");
                continue;
            }

            var changed = change(line);
            Assert.That(changed, Is.Not.EqualTo(line), "the line is another one");
            if (changed != null && moveToEnd)
                moved = changed;
            else if (changed != null)
                writer.Write(changed + "\n");
        }

        foreach (var line in appended)
            writer.Write(line + "\n");

        if (moved != null)
            writer.Write(moved + "\n");
    }

    #endregion
}
