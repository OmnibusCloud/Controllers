using System.Text;
using System.Text.RegularExpressions;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The crafted exports: the base with one defect each, in canonical form unless the defect is
/// the lack of it. They are the shapes two measurements fed to every reader and kernel of the
/// toolchain (kernels crashed on some, stalled on others, and disagreed on the malformed ones);
/// here each is written again by code, the large ones as a stream that is never held whole.
/// </summary>
internal static class ProofExportCrafted
{
    #region Constants

    private const int PIECE_LINES = 4_096;
    private const int MEBIBYTE = 1024 * 1024;
    private const string REGULAR_HINT = "{\"regular\":1}";

    private static readonly Regex VALUE = new("\"value\":[0-9]+", RegexOptions.CultureInvariant);

    #endregion

    #region Functions

    /// <summary>
    /// Writes a crafted export.
    /// </summary>
    /// <param name="label">Its label.</param>
    /// <returns>Its bytes, as a stream that cannot seek.</returns>
    public static Stream Write(string label)
    {
        var sample = ProofExportSample.Base();
        var b = sample.Export;
        switch (label)
        {
            case "ok":
                break;

            case "truncated-midline":
                b.Lines[^1] = b.Lines[^1][..(b.Lines[^1].Length / 2)];
                break;

            case "truncated-decl":
            case "cut-before-theorems":
                b.Lines.RemoveRange(sample.TrueLine, b.Lines.Count - sample.TrueLine);
                break;

            case "malformed-json":
                b.Lines.Insert(b.Lines.Count / 2, "{\"in\":");
                break;

            case "unknown-kind":
                b.Lines.Add("{\"widget\":{\"name\":1}}");
                break;

            case "index-reused":
                b.Lines.Add("{\"in\":1,\"str\":{\"pre\":0,\"str\":\"again\"}}");
                break;

            case "cycle":
                b.Lines.Add($"{{\"app\":{{\"arg\":0,\"fn\":{b.NextExpression + 1}}},\"ie\":{b.NextExpression}}}");
                b.Lines.Add($"{{\"app\":{{\"arg\":0,\"fn\":{b.NextExpression}}},\"ie\":{b.NextExpression + 1}}}");
                b.Definition(b.Name("sum_cycle"), sample.Nat, b.NextExpression);
                break;

            case "self-reference":
                b.Lines.Add($"{{\"app\":{{\"arg\":{b.NextExpression},\"fn\":{b.NextExpression}}},\"ie\":{b.NextExpression}}}");
                b.Definition(b.Name("sum_self"), sample.Nat, b.NextExpression);
                break;

            case "duplicate-decl":
                b.Lines.Add(b.Lines[sample.TrueLine]);
                break;

            case "meta-missing":
                b.Lines.RemoveAt(0);
                break;

            case "meta-3.2.0":
            case "meta-9.0.0":
                b.Lines[0] = ProofExportBuilder.Meta(format: label["meta-".Length..]);
                break;

            case "literal-100000":
            case "literal-1000000":
            case "literal-10000000":
                b.Definition(b.Name("sum_big"), sample.Nat, b.NatVal(new string('7', int.Parse(label["literal-".Length..]))));
                break;

            case "json-number-1e100000":
            case "json-number-1e10000000000":
                b.Lines[1] = b.Lines[1][..^1] + $",\"zz\":{label["json-number-".Length..]}}}";
                break;

            case "json-nesting":
                b.Lines.Insert(2, "{\"zz\":" + new string('[', 200_000) + new string(']', 200_000) + "}");
                break;

            case "deep-term-100000":
            case "deep-term-1000000":
                return Pieces(b, DeepTerm(b, sample, int.Parse(label["deep-term-".Length..])));

            case "deep-level":
                DeepLevel(b);
                break;

            case "shared-bomb":
                b.Definition(b.Name("sum_bomb"), sample.Nat, Bomb(b, sample, again: false));
                b.Definition(b.Name("sum_bomb2"), sample.Nat, Bomb(b, sample, again: false));
                break;

            case "shared-bomb-error":
                b.Definition(b.Name("sum_bomb"), sample.String, Bomb(b, sample, again: false));
                break;

            case "duplicate-entries":
                BombTwice(b, sample);
                break;

            case "unary-recursion":
                b.Lines[sample.LiteralLine] = b.Lines[sample.LiteralLine].Replace("\"377\"", "\"1000000000\"");
                break;

            case "false-theorem":
                b.Lines[sample.OtherLine] = VALUE.Replace(b.Lines[sample.OtherLine], VALUE.Match(b.Lines[sample.TrueLine]).Value);
                break;

            case "statement-redefined":
                var defined = b.Lines.FindIndex(line => line.Contains(REGULAR_HINT));
                b.Lines[defined] = VALUE.Replace(b.Lines[defined], $"\"value\":{sample.Zero}");
                b.Lines[sample.SlowLine] = VALUE.Replace(b.Lines[sample.SlowLine], $"\"value\":{sample.Zero}");
                break;

            case "long-string":
                return Pieces(b, LongString(b, sample, 64));

            case "long-string-1g":
                return Pieces(b, LongString(b, sample, 1024));

            case "hints-changed":
                var hinted = b.Lines.FindIndex(line => line.Contains(REGULAR_HINT));
                b.Lines[hinted] = b.Lines[hinted].Replace(REGULAR_HINT, "{\"regular\":2}");
                break;

            case "theorem-removed":
                b.Lines.RemoveAt(sample.SlowLine);
                break;

            default:
                throw new ArgumentException($"no crafted export is called {label}", nameof(label));
        }

        return new ProofPiecesStream(b.ToBytes(), seed: label.Length, mostBytes: 64 * 1024);
    }

    #endregion

    #region Tools

    private static Stream Pieces(ProofExportBuilder head, IEnumerable<ReadOnlyMemory<byte>> tail)
    {
        IEnumerable<ReadOnlyMemory<byte>> All()
        {
            yield return head.ToBytes();
            foreach (var piece in tail)
                yield return piece;
        }

        return new ProofPiecesStream(All());
    }

    /// <summary>The successor applied so many times, one application a line, and a definition of it.</summary>
    private static IEnumerable<ReadOnlyMemory<byte>> DeepTerm(ProofExportBuilder b, ProofExportSample sample, int depth)
    {
        var first = b.NextExpression;
        var name = b.NextName;
        var text = new StringBuilder();
        for (var index = 0; index < depth; index++)
        {
            var argument = index == 0 ? sample.Zero : first + index - 1;
            text.Append("{\"app\":{\"arg\":").Append(argument).Append(",\"fn\":").Append(sample.Succ).Append("},\"ie\":").Append(first + index).Append("}\n");
            if ((index + 1) % PIECE_LINES != 0)
                continue;

            yield return Encoding.UTF8.GetBytes(text.ToString());
            text.Clear();
        }

        text.Append($"{{\"in\":{name},\"str\":{{\"pre\":0,\"str\":\"sum_deep\"}}}}\n");
        text.Append($"{{\"def\":{{\"all\":[{name}],\"hints\":{{\"regular\":1}},\"levelParams\":[],\"name\":{name},\"safety\":\"safe\",\"type\":{sample.Nat},\"value\":{first + depth - 1}}}}}\n");
        yield return Encoding.UTF8.GetBytes(text.ToString());
    }

    private static void DeepLevel(ProofExportBuilder b)
    {
        long level = 0;
        long below = 0;
        for (var depth = 0; depth < 100_000; depth++)
        {
            below = level;
            level = b.Succ(level);
        }

        b.Definition(b.Name("sum_level"), b.Sort(level), b.Sort(below));
    }

    /// <summary>A term of 2^200 nodes as a tree and four hundred as a graph: two hundred doublings.</summary>
    private static long Bomb(ProofExportBuilder b, ProofExportSample sample, bool again)
    {
        var current = sample.Zero;
        for (var level = 0; level < 200; level++)
            current = b.App(b.App(sample.Add, current, again), current, again);

        return current;
    }

    /// <summary>The same term built twice, the second time as new entries, and a theorem that the two are equal.</summary>
    private static void BombTwice(ProofExportBuilder b, ProofExportSample sample)
    {
        var first = b.Name("sum_bomb");
        b.Definition(first, sample.Nat, Bomb(b, sample, again: false));
        var second = b.Name("sum_bomb2");
        b.Definition(second, sample.Nat, Bomb(b, sample, again: true));
        var eq = b.App(b.App(b.App(b.Const(sample.EqName, sample.One), sample.Nat), b.Const(first)), b.Const(second));
        var refl = b.App(b.App(b.Const(sample.ReflName, sample.One), sample.Nat), b.Const(first));
        b.Theorem(b.Name("sum_bomb_eq"), eq, refl);
    }

    /// <summary>A string literal of so many mebibytes on one line, and a definition of it.</summary>
    private static IEnumerable<ReadOnlyMemory<byte>> LongString(ProofExportBuilder b, ProofExportSample sample, int mebibytes)
    {
        var expression = b.NextExpression;
        var name = b.NextName;
        var block = new byte[MEBIBYTE];
        Array.Fill(block, (byte)'x');

        yield return Encoding.UTF8.GetBytes($"{{\"ie\":{expression},\"strVal\":\"");
        for (var index = 0; index < mebibytes; index++)
            yield return block;

        yield return Encoding.UTF8.GetBytes("\"}\n"
            + $"{{\"in\":{name},\"str\":{{\"pre\":0,\"str\":\"sum_long\"}}}}\n"
            + $"{{\"def\":{{\"all\":[{name}],\"hints\":{{\"regular\":1}},\"levelParams\":[],\"name\":{name},\"safety\":\"safe\",\"type\":{sample.String},\"value\":{expression}}}}}\n");
    }

    #endregion
}
