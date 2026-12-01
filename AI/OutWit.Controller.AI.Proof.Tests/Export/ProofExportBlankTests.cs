using System.Text;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The rule that a line holds no blank outside its strings: a space, a tab or a carriage return
/// between the tokens of a line, before the first or after the last, is the refusal
/// <c>json_invalid</c>, on the meta line and inside the data of a metadata node as anywhere
/// else; the same bytes inside a string are text and are taken.
/// </summary>
[TestFixture]
public sealed class ProofExportBlankTests
{
    #region Refusal Tests

    [TestCase(' ')]
    [TestCase('\t')]
    [TestCase('\r')]
    public void ABlankOutsideAStringIsRefusedWhereverItStandsTest(char blank)
    {
        // Every line of two exports that hold every kind of line between them, and every place
        // of each line that is outside a string: the start, the end, and between any two bytes.
        var failures = new List<string>();
        var runs = 0;
        foreach (var (export, theorems) in new[] { (ProofExportSample.Base().Export, ProofExportSample.THEOREMS.ToArray()), (ProofExportSample.Other(), new[] { "\u03b1.theorem" }) })
        {
            ProofExportRuns.Accepted(ProofExportRuns.Check(export, theorems));
            for (var index = 1; index < export.Lines.Count; index++)
            {
                var line = export.Lines[index];
                foreach (var place in Outside(line))
                {
                    export.Lines[index] = line.Insert(place, blank.ToString());
                    var verdict = ProofExportRuns.Check(export, theorems);
                    runs++;
                    if (verdict.Verdict != ProofExportCodes.JSON_INVALID || verdict.Line != index + 1 || verdict.Reason != ProofExportBlanks.REASON)
                        failures.Add($"line {index + 1}, place {place} of {line}: {verdict.Verdict} at line {verdict.Line}: {verdict.Reason}");
                }

                export.Lines[index] = line;
            }
        }

        TestContext.Out.WriteLine($"{runs} places");
        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(runs, Is.GreaterThan(2_000));
            Assert.That(ProofExportSample.Other().Lines.Count(line => line.Contains("\"mdata\":{\"data\":{\"note\":[1,{\"deep\":\"x\"}]}", StringComparison.Ordinal)), Is.EqualTo(1),
                "the data of a metadata node is among the places");
        });
    }

    [TestCase(' ')]
    [TestCase('\t')]
    [TestCase('\r')]
    public void ABlankOutsideAStringOfTheMetaLineIsRefusedByTheCheckAndByTheLookTest(char blank)
    {
        var export = ProofExportSample.Tiny();
        var meta = export.Lines[0];
        var failures = new List<string>();
        var places = Outside(meta).ToList();
        foreach (var place in places)
        {
            export.Lines[0] = meta.Insert(place, blank.ToString());
            var bytes = export.ToBytes();
            var verdict = ProofExportRuns.Check(bytes);
            var look = ProofExportPrecheck.ReadMeta(new MemoryStream(bytes), ProofExportRuns.Expect(bytes));
            if (verdict.Verdict != ProofExportCodes.JSON_INVALID || verdict.Line != 1 || verdict.Reason != ProofExportBlanks.REASON)
                failures.Add($"place {place}: {verdict.Verdict} at line {verdict.Line}: {verdict.Reason}");

            if (look.Verdict != ProofExportCodes.JSON_INVALID || look.Reason != ProofExportBlanks.REASON || look.Exporter.Length > 0)
                failures.Add($"the look, place {place}: {look.Verdict}: {look.Reason}");
        }

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(places, Has.Count.GreaterThan(30));
            Assert.That(places, Has.Member(0), "the start of the line is among the places");
            Assert.That(places, Has.Member(meta.Length), "and its end");
        });
    }

    [Test]
    public void AnExportWithCarriageReturnsBeforeItsLineFeedsIsRefusedTest()
    {
        // The exporter ends a line with a line feed alone. The same export with the line ends of
        // another system is another file, and is not read as the same export.
        var export = ProofExportSample.Base().Export;
        var everyLine = Encoding.UTF8.GetBytes(string.Concat(export.Lines.Select(line => line + "\r\n")));
        var oneLine = Encoding.UTF8.GetBytes(string.Concat(export.Lines.Select((line, index) => line + (index == 4 ? "\r\n" : "\n"))));

        var first = ProofExportRuns.Check(everyLine, ProofExportRuns.Expect(everyLine, [.. ProofExportSample.THEOREMS]));
        var fifth = ProofExportRuns.Check(oneLine, ProofExportRuns.Expect(oneLine, [.. ProofExportSample.THEOREMS]));

        ProofExportRuns.Refused(first, ProofExportCodes.JSON_INVALID, 1);
        ProofExportRuns.Refused(fifth, ProofExportCodes.JSON_INVALID, 5);
        Assert.That(fifth.Reason, Is.EqualTo(ProofExportBlanks.REASON));
    }

    #endregion

    #region Honest Tests

    [Test]
    public void TheSameBytesInsideAStringAreTextTest()
    {
        // In the text of a name, in a string literal, and in a string and a key of a metadata
        // node's data. A space stands as itself; a tab and a carriage return are control
        // characters, which JSON writes escaped, and the escape is no blank.
        var export = new ProofExportBuilder();
        var spaced = export.Str(0, " a name with blanks ");
        var controls = export.Str(spaced, "a tab\tand a return\r");
        var sort = export.Sort(0);
        var literal = export.StrVal("  two words,\ta tab,\ra return ");
        var tagged = export.Mdata("{\"a key\":\" a value \",\"more\":[\"x y\",{\"deep key \":\"\\t\\r \"}]}", literal);
        export.Definition(controls, sort, tagged);
        export.Theorem(export.Name("the theorem"), sort, literal);

        var verdict = ProofExportRuns.Check(export, "the theorem");

        ProofExportRuns.Accepted(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(export.Lines.Count(line => line.Contains(' ')), Is.EqualTo(5), "two names, the literal, the metadata node and the theorem's name hold spaces");
            Assert.That(export.Lines.Any(line => line.Contains('\t') || line.Contains('\r')), Is.False, "the builder writes a control character escaped, as the exporter does");
            Assert.That(verdict.Names, Is.EqualTo(export.NextName));
            Assert.That(verdict.Expressions, Is.EqualTo(export.NextExpression));
            Assert.That(verdict.Theorems, Is.EqualTo(1));
        });
    }

    [TestCase('\t')]
    [TestCase('\r')]
    public void ATabOrACarriageReturnWrittenUnescapedInsideAStringIsNoJsonTest(char blank)
    {
        // Not this rule's business (the byte is inside a string), and still no export: a string
        // of JSON holds no control character as itself.
        var export = ProofExportSample.Tiny();
        export.Lines[1] = export.Lines[1].Replace("\"A\"", $"\"A{blank}B\"");

        var verdict = ProofExportRuns.Check(export);

        ProofExportRuns.Refused(verdict, ProofExportCodes.JSON_INVALID, 2);
        Assert.That(verdict.Reason, Is.Not.EqualTo(ProofExportBlanks.REASON));
    }

    #endregion

    #region Walk Tests

    [TestCase("", false)]
    [TestCase("{\"a\":1}", false)]
    [TestCase("{\"a b\":\" c \\t\"}", false)]
    [TestCase("{\"a\":\"an escaped \\\" quote closes nothing\"}", false)]
    [TestCase("{\"a\":\"an escaped backslash \\\\\\\" and then a quote\"}", false)]
    [TestCase("\"a string left open ", false)]
    [TestCase("{\"a\":\"a string that ends the line with a backslash \\", false)]
    [TestCase(" ", true)]
    [TestCase("\t", true)]
    [TestCase("\r", true)]
    [TestCase(" {\"a\":1}", true)]
    [TestCase("{\"a\":1} ", true)]
    [TestCase("{\"a\":1}\r", true)]
    [TestCase("{\"a\": 1}", true)]
    [TestCase("{\"a\" :1}", true)]
    [TestCase("{\"a\":1,\t\"b\":2}", true)]
    [TestCase("{\"a\":[1, 2]}", true)]
    [TestCase("{\"a b\":\" c \" }", true)]
    [TestCase("{\"a\":\"an escaped backslash escapes no quote \\\\\" }", true)]
    [TestCase("{\"a\":\"\\\\\\\\\",\"b\":\"\\\"\" ,\"c\":1}", true)]
    [TestCase("{\"a\":\"b\"} {\"c\":\"d\"}", true)]
    public void TheWalkKnowsWhereAStringIsTest(string line, bool outside)
    {
        Assert.That(ProofExportBlanks.Outside(Encoding.UTF8.GetBytes(line)), Is.EqualTo(outside));
    }

    [Test]
    public void TheWalkAgreesWithAScanWrittenApartOnEveryPlaceOfALineTest()
    {
        // A blank put at any place of a line is outside a string by this rule exactly where the
        // test's own scan of the line says so. (Not right after a backslash: a blank there
        // takes the escape for itself, and the line is another one.)
        var failures = new List<string>();
        var inside = 0;
        foreach (var line in ProofExportSample.Other().Lines)
        {
            var outside = Outside(line).ToHashSet();
            for (var place = 0; place <= line.Length; place++)
            {
                if (place > 0 && line[place - 1] == '\\')
                    continue;

                inside += outside.Contains(place) ? 0 : 1;
                if (ProofExportBlanks.Outside(Encoding.UTF8.GetBytes(line.Insert(place, " "))) != outside.Contains(place))
                    failures.Add($"place {place} of {line}");
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(failures, Is.Empty);
            Assert.That(inside, Is.GreaterThan(100), "places inside strings are among them");
        });
    }

    [Test]
    public void ALineOfManyStringsWithBlanksInsideIsWalkedWithoutAnAllocationTest()
    {
        // 50,000 strings, a blank in each, quotes and backslashes escaped among them; then the
        // same line with one blank after its last string.
        var text = new StringBuilder("[");
        for (var index = 0; index < 50_000; index++)
            text.Append(index == 0 ? "" : ",").Append("\"a b \\\" c \\\\\"");
        var clean = Encoding.UTF8.GetBytes(text.ToString() + "]");
        var blank = Encoding.UTF8.GetBytes(text.ToString() + " ]");
        ProofExportBlanks.Outside(clean);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var cleanOutside = ProofExportBlanks.Outside(clean);
        var blankOutside = ProofExportBlanks.Outside(blank);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Multiple(() =>
        {
            Assert.That(cleanOutside, Is.False);
            Assert.That(blankOutside, Is.True);
            Assert.That(allocated, Is.Zero);
        });
    }

    #endregion

    #region Tools

    /// <summary>The places of a line that are outside its strings: before the byte at each of them, and the end of the line.</summary>
    private static IEnumerable<int> Outside(string line)
    {
        var inside = false;
        for (var place = 0; place < line.Length; place++)
        {
            if (!inside)
                yield return place;

            if (inside && line[place] == '\\')
                place++;
            else if (line[place] == '"')
                inside = !inside;
        }

        yield return line.Length;
    }

    #endregion
}
