using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// What the fuzz does to a well-formed export, line by line: lines dropped, doubled and
/// swapped, numbers changed, keys turned round, a metadata node added, digits and chains
/// made long, entries written again, the tail written many times, blanks put between tokens
/// and into strings. Some of it leaves the export well formed, most of it does not;
/// which, the pre-check has to say.
/// </summary>
internal static class ProofExportMutations
{
    #region Constants

    /// <summary>How many kinds of change there are.</summary>
    public const int KINDS = 15;

    private const int MOST_NEST = 40;
    private const int MOST_DIGITS = 60;
    private const int MOST_CHAIN = 24;
    private const int LONG_LINE = 3_000;
    private const int MOST_ENTRIES = 600;
    private const int MOST_TEXT = 1_500;

    private static readonly string[] BLANKS = [" ", "\t", "\r"];

    private static readonly string[] NUMBERS = ["0", "1", "2", "7", "268435455", "268435456", "4294967296", "18446744073709551615", "18446744073709551616", "-1", "1.5", "1e3"];

    private static readonly byte[] HOSTILE = [.. Encoding.ASCII.GetBytes("{}[]\",:\\0123456789eE+-. \n\ttfnu"), 0x00, 0x7F, 0x80, 0xC3, 0xFF];

    #endregion

    #region Functions

    /// <summary>
    /// Changes the lines of an export in one way.
    /// </summary>
    /// <param name="lines">The lines; changed in place.</param>
    /// <param name="kind">Which change, below <see cref="KINDS"/>.</param>
    /// <param name="random">The source of every choice.</param>
    public static void Apply(List<string> lines, int kind, Random random)
    {
        if (lines.Count == 0)
        {
            lines.Add(ProofExportBuilder.Meta());
            return;
        }

        var at = random.Next(lines.Count);
        switch (kind)
        {
            case 0:
                lines.RemoveAt(at);
                break;

            case 1:
                lines.Insert(random.Next(lines.Count + 1), lines[at]);
                break;

            case 2:
                var other = random.Next(lines.Count);
                (lines[at], lines[other]) = (lines[other], lines[at]);
                break;

            case 3:
                lines[at] = Renumber(lines[at], random);
                break;

            case 4:
                lines[at] = TurnKeys(lines[at], random);
                break;

            case 5:
                // A metadata node, as the exporter writes one when it is asked to, with a nest of
                // some depth for its data: no export may hold one.
                var depth = random.Next(MOST_NEST);
                var open = random.Next(2) == 0 ? "[" : "{\"k\":";
                var close = open == "[" ? "]" : "}";
                lines.Add($"{{\"ie\":{Count(lines, "\"ie\":")},\"mdata\":{{\"data\":{{\"k\":{Repeat(open, depth)}0{Repeat(close, depth)}}},\"expr\":0}}}}");
                break;

            case 6:
                lines.Add($"{{\"ie\":{Count(lines, "\"ie\":")},\"natVal\":\"{new string('7', 1 + random.Next(MOST_DIGITS))}\"}}");
                break;

            case 7:
                Chain(lines, 1 + random.Next(MOST_CHAIN));
                break;

            case 8:
                Again(lines, at);
                break;

            case 9:
                var tail = lines.Skip(1 + random.Next(lines.Count)).ToList();
                for (var copy = random.Next(8); copy > 0; copy--)
                    lines.AddRange(tail);
                break;

            case 10:
                // A line too long whatever it holds, or a long one within the limit.
                if (random.Next(2) == 0)
                    lines[at] += new string(' ', LONG_LINE);
                else
                    lines.Add($"{{\"ie\":{Count(lines, "\"ie\":")},\"strVal\":\"{new string('x', random.Next(MOST_TEXT))}\"}}");
                break;

            case 11:
                var theorem = lines.FindIndex(line => line.StartsWith("{\"thm\"", StringComparison.Ordinal));
                if (theorem >= 0)
                    lines.RemoveAt(theorem);
                break;

            case 12:
                var next = Count(lines, "\"ie\":");
                for (var more = random.Next(3) == 0 ? random.Next(MOST_ENTRIES) : random.Next(8); more >= 0; more--)
                    lines.Add($"{{\"bvar\":{1000 + next},\"ie\":{next++}}}");
                break;

            case 13:
                lines[at] = Blank(lines[at], random);
                break;

            default:
                lines[at] = lines[at].Replace("\"", random.Next(2) == 0 ? "'" : "\\u0022");
                break;
        }
    }

    /// <summary>
    /// Changes the bytes of an export: cut somewhere, or a few bytes replaced.
    /// </summary>
    /// <param name="bytes">The export.</param>
    /// <param name="random">The source of every choice.</param>
    /// <returns>The changed bytes.</returns>
    public static byte[] Damage(byte[] bytes, Random random)
    {
        if (bytes.Length == 0)
            return bytes;

        if (random.Next(2) == 0)
            return bytes[..random.Next(bytes.Length)];

        var damaged = (byte[])bytes.Clone();
        for (var flips = 1 + random.Next(3); flips > 0; flips--)
            damaged[random.Next(damaged.Length)] = HOSTILE[random.Next(HOSTILE.Length)];

        return damaged;
    }

    #endregion

    #region Tools

    private static string Repeat(string text, int times)
    {
        return string.Concat(Enumerable.Repeat(text, times));
    }

    /// <summary>How many lines hold a key: the next index of the key's kind when the export is canonical.</summary>
    private static int Count(List<string> lines, string key)
    {
        return lines.Count(line => line.Contains(key, StringComparison.Ordinal));
    }

    /// <summary>Puts a blank into a line: at its start, at its end, or anywhere, which may be inside a string.</summary>
    private static string Blank(string line, Random random)
    {
        var where = random.Next(4) switch
        {
            0 => 0,
            1 => line.Length,
            _ => random.Next(line.Length + 1)
        };

        return line.Insert(where, BLANKS[random.Next(BLANKS.Length)]);
    }

    /// <summary>Replaces one number of a line by another.</summary>
    private static string Renumber(string line, Random random)
    {
        var starts = new List<int>();
        for (var index = 1; index < line.Length; index++)
        {
            if (char.IsAsciiDigit(line[index]) && line[index - 1] is ':' or '[' or ',')
                starts.Add(index);
        }

        if (starts.Count == 0)
            return line;

        var start = starts[random.Next(starts.Count)];
        var end = start;
        while (end < line.Length && char.IsAsciiDigit(line[end]))
            end++;

        var number = random.Next(3) == 0 ? NUMBERS[random.Next(NUMBERS.Length)] : (BigInteger.Parse(line[start..end]) + random.Next(-2, 3)).ToString();
        return line[..start] + number + line[end..];
    }

    /// <summary>Writes the keys of a line's object, or of the object under its first key, in the opposite order.</summary>
    private static string TurnKeys(string line, Random random)
    {
        try
        {
            if (JsonNode.Parse(line) is not JsonObject whole)
                return line;

            var target = random.Next(2) == 0 || whole.Count == 0 || whole.First().Value is not JsonObject inner ? whole : inner;
            var turned = target.Reverse().ToList();
            target.Clear();
            foreach (var (key, value) in turned)
                target[key] = value;

            return whole.ToJsonString();
        }
        catch (Exception fault) when (fault is System.Text.Json.JsonException or ArgumentException)
        {
            // No JSON any more, or a key twice: the line stays as it is.
            return line;
        }
    }

    /// <summary>Appends a chain of applications, each of the one before.</summary>
    private static void Chain(List<string> lines, int length)
    {
        var next = Count(lines, "\"ie\":");
        if (next == 0)
            return;

        for (var index = 0; index < length; index++)
            lines.Add($"{{\"app\":{{\"arg\":0,\"fn\":{next + index - 1}}},\"ie\":{next + index}}}");
    }

    /// <summary>Appends an entry of the export once more, under the next index of its kind.</summary>
    private static void Again(List<string> lines, int at)
    {
        foreach (var key in new[] { "\"ie\":", "\"il\":", "\"in\":" })
        {
            var position = lines[at].IndexOf(key, StringComparison.Ordinal);
            if (position < 0)
                continue;

            var start = position + key.Length;
            var end = start;
            while (end < lines[at].Length && char.IsAsciiDigit(lines[at][end]))
                end++;

            var next = Count(lines, key) + (key == "\"ie\":" ? 0 : 1);
            lines.Add(lines[at][..start] + next + lines[at][end..]);
            return;
        }
    }

    #endregion
}
