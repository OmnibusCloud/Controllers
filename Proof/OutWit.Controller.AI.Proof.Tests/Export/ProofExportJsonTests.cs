using System.Text;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The rule <c>json_invalid</c>: a line is one JSON object of a kind the format has, with the
/// format's keys in the exporter's order and no other; it nests no deeper than 16, and its
/// numbers are natural numbers below 2^64. The honest shape of every line here is in the two
/// samples, which hold every kind and are accepted.
/// </summary>
[TestFixture]
public sealed class ProofExportJsonTests
{
    #region Constants

    private const string AXIOM = "{\"axiom\":{\"isUnsafe\":false,\"levelParams\":[],\"name\":9,\"type\":0}}";

    /// <summary>
    /// Lines that are not written as the exporter writes one, appended to the base. <c>N</c>,
    /// <c>L</c> and <c>E</c> stand for the next name, level and expression of the base. Name 9 of
    /// the base is bound and nothing is declared under it.
    /// </summary>
    private static readonly string[] BROKEN =
    [
        // No JSON object.
        "{\"in\":",
        "",
        "   ",
        "7",
        "\"app\"",
        "null",
        "[{\"bvar\":77,\"ie\":E}]",
        "{\"bvar\":77,\"ie\":E}{\"bvar\":78,\"ie\":E+1}",
        "{\"bvar\":77,\"ie\":E} x",
        "{\"bvar\":77,\"ie\":E,}",
        "{\"bvar\":77,/* note */\"ie\":E}",
        "{'bvar':77,'ie':E}",
        // No kind of the format, or more than one thing in a line.
        "{\"widget\":{\"name\":1}}",
        "{\"ie\":E}",
        "{}",
        "{\"bvar\":77,\"ie\":E,\"zz\":1}",
        "{\"bvar\":77,\"ie\":E,\"zz\":1e100000}",
        "{\"bvar\":77,\"ie\":E,\"sort\":0}",
        "{\"bvar\":77,\"bvar\":78,\"ie\":E}",
        "{\"bvar\":77,\"ie\":E,\"ie\":E}",
        "{\"bvar\":77,\"ie\":E,\"il\":L}",
        "{\"Bvar\":77,\"ie\":E}",
        "{\"bv\\u0061r\":77,\"ie\":E}",
        "{\"bvar\":77,\"i\\u0065\":E}",
        // Keys out of the exporter's order.
        "{\"ie\":E,\"bvar\":77}",
        "{\"sort\":0,\"ie\":E}",
        "{\"app\":{\"fn\":0,\"arg\":1},\"ie\":E}",
        "{\"in\":N,\"str\":{\"str\":\"x\",\"pre\":0}}",
        // The index key of another kind, a declaration with an index, an entry without one.
        "{\"bvar\":77,\"in\":N}",
        "{\"il\":L,\"sort\":0}",
        "{\"in\":N,\"succ\":0}",
        "{\"axiom\":{\"isUnsafe\":false,\"levelParams\":[],\"name\":9,\"type\":0},\"ie\":E}",
        "{\"bvar\":77}",
        "{\"str\":{\"pre\":0,\"str\":\"x\"}}",
        // A key missing, a key too many, a value of another type.
        "{\"app\":{\"arg\":0},\"ie\":E}",
        "{\"app\":{\"arg\":0,\"fn\":1,\"more\":2},\"ie\":E}",
        "{\"app\":[0,1],\"ie\":E}",
        "{\"app\":{\"arg\":\"0\",\"fn\":1},\"ie\":E}",
        "{\"bvar\":\"77\",\"ie\":E}",
        "{\"bvar\":77,\"ie\":\"E\"}",
        "{\"il\":L,\"max\":[0]}",
        "{\"il\":L,\"max\":[0,0,0]}",
        "{\"il\":L,\"max\":{\"a\":0,\"b\":0}}",
        "{\"const\":{\"name\":1,\"us\":0},\"ie\":E}",
        "{\"const\":{\"name\":1,\"us\":[\"0\"]},\"ie\":E}",
        "{\"ie\":E,\"letE\":{\"body\":0,\"name\":1,\"nondep\":\"false\",\"type\":0,\"value\":0}}",
        "{\"ie\":E,\"letE\":{\"body\":0,\"name\":1,\"nondep\":0,\"type\":0,\"value\":0}}",
        "{\"ie\":E,\"strVal\":7}",
        "{\"in\":N,\"str\":{\"pre\":0,\"str\":null}}",
        // A number that is no natural number below 2^64.
        "{\"bvar\":-1,\"ie\":E}",
        "{\"bvar\":1.0,\"ie\":E}",
        "{\"bvar\":1e3,\"ie\":E}",
        "{\"bvar\":18446744073709551616,\"ie\":E}",
        "{\"bvar\":1e10000000000,\"ie\":E}",
        "{\"bvar\":077,\"ie\":E}",
        "{\"bvar\":0x4D,\"ie\":E}",
        // A word the format does not have, or one written with an escape.
        "{\"ie\":E,\"lam\":{\"binderInfo\":\"explicit\",\"body\":0,\"name\":1,\"type\":0}}",
        "{\"ie\":E,\"lam\":{\"binderInfo\":\"d\\u0065fault\",\"body\":0,\"name\":1,\"type\":0}}",
        "{\"ie\":E,\"lam\":{\"binderInfo\":0,\"body\":0,\"name\":1,\"type\":0}}",
        "{\"def\":{\"all\":[9],\"hints\":\"regular\",\"levelParams\":[],\"name\":9,\"safety\":\"safe\",\"type\":0,\"value\":0}}",
        "{\"def\":{\"all\":[9],\"hints\":{\"regular\":1,\"more\":2},\"levelParams\":[],\"name\":9,\"safety\":\"safe\",\"type\":0,\"value\":0}}",
        "{\"def\":{\"all\":[9],\"hints\":{\"abbrev\":1},\"levelParams\":[],\"name\":9,\"safety\":\"safe\",\"type\":0,\"value\":0}}",
        "{\"def\":{\"all\":[9],\"hints\":7,\"levelParams\":[],\"name\":9,\"safety\":\"safe\",\"type\":0,\"value\":0}}",
        "{\"def\":{\"all\":[9],\"hints\":\"abbrev\",\"levelParams\":[],\"name\":9,\"safety\":\"sound\",\"type\":0,\"value\":0}}",
        "{\"quot\":{\"kind\":\"mk\",\"levelParams\":[],\"name\":9,\"type\":0}}",
        "{\"axiom\":{\"isUnsafe\":\"no\",\"levelParams\":[],\"name\":9,\"type\":0}}",
        "{\"axiom\":{\"isUnsafe\":false,\"levelParams\":{},\"name\":9,\"type\":0}}",
        // A number literal that is no string of digits.
        "{\"ie\":E,\"natVal\":77}",
        "{\"ie\":E,\"natVal\":\"\"}",
        "{\"ie\":E,\"natVal\":\"7a\"}",
        "{\"ie\":E,\"natVal\":\"-7\"}",
        "{\"ie\":E,\"natVal\":\" 7\"}",
        "{\"ie\":E,\"natVal\":\"077\"}",
        "{\"ie\":E,\"natVal\":\"\\u0037\"}",
        // An inductive block that is no block.
        "{\"inductive\":{\"ctors\":[],\"recs\":[],\"types\":[]}}",
        "{\"inductive\":{\"ctors\":[7],\"recs\":[],\"types\":[]}}",
        "{\"inductive\":{\"recs\":[],\"ctors\":[],\"types\":[]}}",
        // Half of a surrogate pair is no character.
        "{\"in\":N,\"str\":{\"pre\":0,\"str\":\"\\ud83d\"}}",
        "{\"ie\":E,\"strVal\":\"\\ude00\\ud83d\"}",
        "{\"ie\":E,\"strVal\":\"\\ud83dx\"}",
        // A control character written as it is, an escape the grammar does not have.
        "{\"ie\":E,\"strVal\":\"a\tb\"}",
        "{\"ie\":E,\"strVal\":\"a\\qb\"}"
    ];

    #endregion

    #region Rule Tests

    [TestCaseSource(nameof(BROKEN))]
    public void ALineThatIsNotWrittenAsTheExporterWritesOneIsRefusedTest(string line)
    {
        var export = ProofExportSample.Base().Export;
        export.Lines.Add(ProofExportIndexTests.Fill(line, export));

        ProofExportRuns.Refused(ProofExportRuns.Check(export), ProofExportCodes.JSON_INVALID, export.Lines.Count);
    }

    [Test]
    public void TheLinesTheBrokenOnesAreMadeFromAreTakenTest()
    {
        var export = ProofExportSample.Base().Export;
        export.Lines.Add(ProofExportIndexTests.Fill("{\"bvar\":77,\"ie\":E}", export));
        export.Lines.Add(AXIOM);
        export.Lines.Add("{\"def\":{\"all\":[10],\"hints\":{\"regular\":1},\"levelParams\":[],\"name\":10,\"safety\":\"unsafe\",\"type\":0,\"value\":0}}");

        ProofExportRuns.Accepted(ProofExportRuns.Check(export));
    }

    [Test]
    public void ALineThatIsNoUtf8IsRefusedTest()
    {
        var export = ProofExportSample.Base().Export;
        export.Str(0, "caf\u00E9");
        var bytes = export.ToBytes();
        var last = Array.LastIndexOf(bytes, (byte)0xC3);

        ProofExportRuns.Accepted(ProofExportRuns.Check(bytes));
        bytes[last] = 0xE9;
        bytes[last + 1] = (byte)'x';

        ProofExportRuns.Refused(ProofExportRuns.Check(bytes), ProofExportCodes.JSON_INVALID, export.Lines.Count);
    }

    [Test]
    public void ALineNestsNoDeeperThanTheLimitTest()
    {
        // No line of the format needs the sixteen levels the limit allows: the deepest is an
        // inductive block (the line, the block, its recursors, a recursor, its rules, a rule).
        // With the limit lowered to the depth of the base's deepest line the export is taken;
        // one lower, that line is refused.
        var export = ProofExportSample.Base().Export;
        var bytes = export.ToBytes();
        var depths = export.Lines.Select(Depth).ToList();
        var deepest = depths.Max();

        var taken = ProofExportRuns.Check(bytes, limits: new ProofExportLimits { MaxJsonDepth = deepest });
        var refused = ProofExportRuns.Check(bytes, limits: new ProofExportLimits { MaxJsonDepth = deepest - 1 });

        ProofExportRuns.Accepted(taken);
        ProofExportRuns.Refused(refused, ProofExportCodes.JSON_INVALID, depths.IndexOf(deepest) + 1);
        Assert.Multiple(() =>
        {
            Assert.That(export.Lines[depths.IndexOf(deepest)], Does.StartWith("{\"inductive\":"));
            Assert.That(deepest, Is.EqualTo(6).And.LessThan(ProofExportLimits.JSON_DEPTH), "the lines of the format stay far below the limit");
            Assert.That(ProofExportSample.Other().Lines.Max(Depth), Is.LessThanOrEqualTo(deepest));
        });
    }

    [Test]
    public void ALineOfTwoHundredThousandNestedArraysIsRefusedWithoutADeepStackTest()
    {
        var export = ProofExportSample.Base().Export;
        export.Lines.Insert(2, "{\"zz\":" + new string('[', 200_000) + new string(']', 200_000) + "}");

        ProofExportRuns.Refused(ProofExportRuns.Check(export), ProofExportCodes.JSON_INVALID, 3);
    }

    [Test]
    public void AnExportCutInsideItsLastLineIsRefusedTest()
    {
        var bytes = ProofExportSample.Base().Export.ToBytes();
        var lines = bytes.Count(value => value == (byte)'\n');

        var cut = ProofExportRuns.Check(bytes[..^9]);

        ProofExportRuns.Refused(cut, ProofExportCodes.JSON_INVALID, lines);
    }

    [Test]
    public void AnExportWhoseLastLineHasNoLineFeedIsRefusedAsCutShortTest()
    {
        var export = ProofExportSample.Base().Export;
        var bytes = export.ToBytes();

        var verdict = ProofExportRuns.Check(bytes[..^1]);

        ProofExportRuns.Refused(verdict, ProofExportCodes.JSON_INVALID, export.Lines.Count);
        Assert.That(verdict.Reason, Does.Contain("cut short"));
    }

    [Test]
    public void TheReasonShowsOfAnUnknownKeyNoMoreThanATokenTest()
    {
        var export = ProofExportSample.Base().Export;
        export.Lines.Add("{\"" + new string('k', 5_000) + "\":1}");

        var verdict = ProofExportRuns.Check(export);

        ProofExportRuns.Refused(verdict, ProofExportCodes.JSON_INVALID, export.Lines.Count);
        Assert.That(verdict.Reason, Does.Contain(new string('k', 61) + "...'").And.Not.Contain(new string('k', 62)));
    }

    [Test]
    public void ALineFeedInsideAStringEndsTheLineTest()
    {
        // A line feed is never inside a line: the exporter writes it as an escape.
        var export = ProofExportSample.Base().Export;
        var bytes = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(export.ToBytes()) + ProofExportIndexTests.Fill("{\"ie\":E,\"strVal\":\"a\nb\"}", export) + "\n");

        ProofExportRuns.Refused(ProofExportRuns.Check(bytes), ProofExportCodes.JSON_INVALID, export.Lines.Count + 1);
    }

    #endregion

    #region Tools

    /// <summary>How deep the objects and arrays of a line nest.</summary>
    private static int Depth(string line)
    {
        var depth = 0;
        var deepest = 0;
        var inside = false;
        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (inside)
            {
                if (character == '\\')
                    index++;
                else if (character == '"')
                    inside = false;
            }
            else if (character == '"')
            {
                inside = true;
            }
            else if (character is '{' or '[')
            {
                deepest = Math.Max(deepest, ++depth);
            }
            else if (character is '}' or ']')
            {
                depth--;
            }
        }

        return deepest;
    }

    #endregion
}
