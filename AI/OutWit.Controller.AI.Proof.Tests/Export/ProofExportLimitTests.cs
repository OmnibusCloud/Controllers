using System.Text;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The rules with a bound: <c>line_too_long</c>, <c>literal_too_long</c>, <c>term_too_deep</c>
/// and <c>too_large</c>. Each is held at its bound (taken) and one past it (refused), under the
/// ceilings themselves where that is cheap and under lowered limits where it is not.
/// </summary>
[TestFixture]
public sealed class ProofExportLimitTests
{
    #region Line Tests

    [Test]
    public void ALineAtTheBoundIsTakenAndOnePastItRefusedTest()
    {
        var limits = new ProofExportLimits { MaxLineBytes = 200 };
        var prefix = "{\"ie\":0,\"strVal\":\"";
        var atBound = Lines(ProofExportBuilder.Meta(), prefix + new string('x', 200 - prefix.Length - 2) + "\"}");
        var pastBound = Lines(ProofExportBuilder.Meta(), prefix + new string('x', 201 - prefix.Length - 2) + "\"}");

        var taken = ProofExportRuns.Check(atBound, limits: limits);
        var refused = ProofExportRuns.Check(pastBound, limits: limits);

        ProofExportRuns.Accepted(taken);
        Assert.That(taken.LongestLine, Is.EqualTo(200));
        ProofExportRuns.Refused(refused, ProofExportCodes.LINE_TOO_LONG, 2);
    }

    [Test]
    public void ALongLineIsRefusedWhereverItStandsTest()
    {
        var limits = new ProofExportLimits { MaxLineBytes = 2_000 };
        var export = ProofExportSample.Base().Export;
        var blank = new string(' ', 2_500);

        var first = ProofExportRuns.Check(Lines([blank, .. export.Lines]), limits: limits);
        var middle = ProofExportRuns.Check(Lines([.. export.Lines[..20], blank, .. export.Lines[20..]]), limits: limits);
        var last = ProofExportRuns.Check(Lines([.. export.Lines, blank]), limits: limits);
        var unended = ProofExportRuns.Check(Lines([.. export.Lines, blank])[..^1], limits: limits);

        ProofExportRuns.Refused(first, ProofExportCodes.LINE_TOO_LONG, 1);
        ProofExportRuns.Refused(middle, ProofExportCodes.LINE_TOO_LONG, 21);
        ProofExportRuns.Refused(last, ProofExportCodes.LINE_TOO_LONG, export.Lines.Count + 1);
        ProofExportRuns.Refused(unended, ProofExportCodes.LINE_TOO_LONG, export.Lines.Count + 1);
    }

    [Test]
    public void ALineOfSixteenMebibytesIsTakenAndAByteMoreRefusedTest()
    {
        var prefix = "{\"ie\":0,\"strVal\":\"";
        var atBound = Lines(ProofExportBuilder.Meta(), prefix + new string('x', ProofExportLimits.LINE_BYTES - prefix.Length - 2) + "\"}");
        var pastBound = Lines(ProofExportBuilder.Meta(), prefix + new string('x', ProofExportLimits.LINE_BYTES - prefix.Length - 1) + "\"}");

        var taken = ProofExportRuns.Check(atBound);
        var refused = ProofExportRuns.Check(pastBound);

        ProofExportRuns.Accepted(taken);
        Assert.Multiple(() =>
        {
            Assert.That(taken.LongestLine, Is.EqualTo(ProofExportLimits.LINE_BYTES));
            Assert.That(taken.DuplicatesChecked, Is.False, "a literal takes a key of the table for every three bytes: an export of long literals is read without the repeated-entry rule");
        });
        ProofExportRuns.Refused(refused, ProofExportCodes.LINE_TOO_LONG, 2);
    }

    #endregion

    #region Literal Tests

    [TestCase(ProofExportLimits.LITERAL_DIGITS, true)]
    [TestCase(ProofExportLimits.LITERAL_DIGITS + 1, false)]
    [TestCase(1_000_000, false)]
    public void ANumberLiteralHasAtMostAHundredThousandDigitsTest(int digits, bool accepted)
    {
        var export = ProofExportSample.Base().Export;
        export.NatVal(new string('7', digits));

        var verdict = ProofExportRuns.Check(export);

        if (accepted)
        {
            ProofExportRuns.Accepted(verdict);
            Assert.That(verdict.LargestLiteralDigits, Is.EqualTo(digits));
        }
        else
        {
            ProofExportRuns.Refused(verdict, ProofExportCodes.LITERAL_TOO_LONG, export.Lines.Count);
            Assert.That(verdict.Reason, Does.Contain($"{digits} digits"));
        }
    }

    [Test]
    public void ALoweredLiteralLimitRefusesAShorterLiteralTest()
    {
        var export = ProofExportSample.Base().Export;
        var bytes = export.ToBytes();

        ProofExportRuns.Accepted(ProofExportRuns.Check(bytes, limits: new ProofExportLimits { MaxLiteralDigits = 3 }));
        ProofExportRuns.Refused(ProofExportRuns.Check(bytes, limits: new ProofExportLimits { MaxLiteralDigits = 2 }), ProofExportCodes.LITERAL_TOO_LONG, ProofExportSample.Base().LiteralLine + 1);
    }

    [Test]
    public void AStringLiteralIsHeldByTheLineBoundOnlyTest()
    {
        var export = ProofExportSample.Base().Export;
        export.StrVal(new string('7', ProofExportLimits.LITERAL_DIGITS * 2));

        ProofExportRuns.Accepted(ProofExportRuns.Check(export));
    }

    #endregion

    #region Depth Tests

    [TestCase(ProofExportLimits.TERM_DEPTH, true)]
    [TestCase(ProofExportLimits.TERM_DEPTH + 1, false)]
    public void ATermIsAtMostSixteenThousandDeepTest(int depth, bool accepted)
    {
        var sample = ProofExportSample.Base();
        var export = sample.Export;
        var current = sample.Zero;
        for (var level = 1; level < depth; level++)
            current = export.App(sample.Succ, current);

        var verdict = ProofExportRuns.Check(export);

        if (accepted)
        {
            ProofExportRuns.Accepted(verdict);
            Assert.That(verdict.DeepestTerm, Is.EqualTo(depth));
        }
        else
        {
            ProofExportRuns.Refused(verdict, ProofExportCodes.TERM_TOO_DEEP, export.Lines.Count);
        }
    }

    [Test]
    public void DepthIsTheLongestChainThroughAnyPartOfATermTest()
    {
        var limits = new ProofExportLimits { MaxTermDepth = 4 };
        var chains = new (string Name, Func<ProofExportBuilder, long, long> Wrap)[]
        {
            ("the function of an application", (b, e) => b.App(e, b.Sort(0))),
            ("the argument of an application", (b, e) => b.App(b.Sort(0), e)),
            ("the type of a lambda", (b, e) => b.Lam(1, e, b.Sort(0))),
            ("the body of a lambda", (b, e) => b.Lam(1, b.Sort(0), e)),
            ("the type of an arrow", (b, e) => b.Forall(1, e, b.Sort(0))),
            ("the body of an arrow", (b, e) => b.Forall(1, b.Sort(0), e)),
            ("the type of a let", (b, e) => b.Let(1, e, b.Sort(0), b.Sort(0))),
            ("the value of a let", (b, e) => b.Let(1, b.Sort(0), e, b.Sort(0))),
            ("the body of a let", (b, e) => b.Let(1, b.Sort(0), b.Sort(0), e)),
            ("the expression of a projection", (b, e) => b.Proj(1, 0, e)),
            ("the expression of a metadata node", (b, e) => b.Mdata("{}", e))
        };

        Assert.Multiple(() =>
        {
            foreach (var (name, wrap) in chains)
            {
                var export = new ProofExportBuilder();
                export.Str(0, "x");
                var current = export.Bvar(0);
                for (var level = 0; level < 3; level++)
                    current = wrap(export, current);

                var taken = ProofExportRuns.Check(export.ToBytes(), limits: limits);
                wrap(export, current);
                var refused = ProofExportRuns.Check(export.ToBytes(), limits: limits);

                Assert.That(taken.Verdict, Is.EqualTo(ProofExportCodes.ACCEPTED), name);
                Assert.That(taken.DeepestTerm, Is.EqualTo(4), name);
                Assert.That(refused.Verdict, Is.EqualTo(ProofExportCodes.TERM_TOO_DEEP), name);
                Assert.That(refused.Line, Is.EqualTo(export.Lines.Count), name);
            }
        });
    }

    [Test]
    public void ATermSharedManyTimesIsAsDeepAsItsLongestChainTest()
    {
        // Two hundred doublings: 2^200 nodes as a tree, four hundred expressions as a graph.
        var sample = ProofExportSample.Base();
        var current = sample.Zero;
        for (var level = 0; level < 200; level++)
            current = sample.Export.App(sample.Export.App(sample.Add, current), current);

        var verdict = ProofExportRuns.Check(sample.Export);

        ProofExportRuns.Accepted(verdict);
        Assert.That(verdict.DeepestTerm, Is.EqualTo(401));
    }

    [Test]
    public void ALevelMayNestAsDeepAsItLikesTest()
    {
        var export = ProofExportSample.Base().Export;
        long level = 0;
        for (var depth = 0; depth < 100_000; depth++)
            level = export.Succ(level);
        export.Sort(level);

        ProofExportRuns.Accepted(ProofExportRuns.Check(export));
    }

    #endregion

    #region Size Tests

    [Test]
    public void AnExportHasAtMostSoManyLinesTest()
    {
        var export = ProofExportSample.Base().Export;
        var bytes = export.ToBytes();

        var taken = ProofExportRuns.Check(bytes, limits: new ProofExportLimits { MaxLines = export.Lines.Count });
        var refused = ProofExportRuns.Check(bytes, limits: new ProofExportLimits { MaxLines = export.Lines.Count - 1 });

        ProofExportRuns.Accepted(taken);
        ProofExportRuns.Refused(refused, ProofExportCodes.TOO_LARGE, export.Lines.Count);
    }

    [Test]
    public void AnExportHasAtMostSoManyBytesAndNothingPastThemIsReadTest()
    {
        var bytes = ProofExportSample.Base().Export.ToBytes();
        var stream = new ProofPiecesStream(bytes, seed: 1);

        var taken = ProofExportRuns.Check(bytes, limits: new ProofExportLimits { MaxBytes = bytes.Length });
        var refused = ProofExportPrecheck.Check(stream, ProofExportRuns.Expect(bytes), new ProofExportLimits { MaxBytes = bytes.Length - 1 });

        ProofExportRuns.Accepted(taken);
        ProofExportRuns.Hold(refused);
        ProofExportRuns.Refused(refused, ProofExportCodes.TOO_LARGE, 0);
        Assert.Multiple(() =>
        {
            Assert.That(refused.Sha256, Is.Empty, "the export was not read to its end");
            Assert.That(refused.Bytes, Is.Zero);
            Assert.That(stream.BytesRead, Is.EqualTo(bytes.Length), "one byte past the ceiling, to know that there is one");
        });
    }

    [Test]
    public void ALineBrokenBeforeTheByteCeilingIsRefusedForWhatItIsTest()
    {
        // The lines wholly inside the ceiling are read first: a broken one among them is the refusal.
        var export = ProofExportSample.Base().Export;
        export.Lines.Insert(5, "{\"widget\":1}");
        var bytes = export.ToBytes();

        var verdict = ProofExportRuns.Check(bytes, limits: new ProofExportLimits { MaxBytes = bytes.Length - 1 });

        ProofExportRuns.Refused(verdict, ProofExportCodes.JSON_INVALID, 6);
    }

    #endregion

    #region Limits Tests

    [Test]
    public void ALimitsObjectOnlyLowersTheCeilingsTest()
    {
        var raised = new ProofExportLimits
        {
            MaxLineBytes = int.MaxValue, MaxLiteralDigits = int.MaxValue, MaxTermDepth = int.MaxValue, MaxJsonDepth = int.MaxValue,
            MaxBytes = long.MaxValue, MaxLines = long.MaxValue, MaxBlobBytes = long.MaxValue, MaxDuplicateEntries = long.MaxValue
        };
        var lowered = new ProofExportLimits
        {
            MaxLineBytes = 0, MaxLiteralDigits = -5, MaxTermDepth = 0, MaxJsonDepth = 0, MaxBytes = 0, MaxLines = -1, MaxBlobBytes = 0, MaxDuplicateEntries = 0
        };

        Assert.Multiple(() =>
        {
            foreach (var limits in new[] { raised, ProofExportLimits.Default })
            {
                Assert.That(limits.MaxLineBytes, Is.EqualTo(ProofExportLimits.LINE_BYTES).And.EqualTo(16 * 1024 * 1024));
                Assert.That(limits.MaxLiteralDigits, Is.EqualTo(ProofExportLimits.LITERAL_DIGITS).And.EqualTo(100_000));
                Assert.That(limits.MaxTermDepth, Is.EqualTo(ProofExportLimits.TERM_DEPTH).And.EqualTo(16_384));
                Assert.That(limits.MaxJsonDepth, Is.EqualTo(ProofExportLimits.JSON_DEPTH).And.EqualTo(16));
                Assert.That(limits.MaxBytes, Is.EqualTo(ProofExportLimits.EXPORT_BYTES).And.EqualTo(16L << 30));
                Assert.That(limits.MaxLines, Is.EqualTo(ProofExportLimits.EXPORT_LINES).And.EqualTo(300_000_000));
                Assert.That(limits.MaxBlobBytes, Is.EqualTo(ProofExportLimits.BLOB_BYTES).And.EqualTo(16L << 30));
                Assert.That(limits.MaxDuplicateEntries, Is.EqualTo(ProofExportLimits.DUPLICATE_ENTRIES).And.EqualTo(128_000_000));
            }

            Assert.That(new long[] { lowered.MaxLineBytes, lowered.MaxLiteralDigits, lowered.MaxTermDepth, lowered.MaxJsonDepth, lowered.MaxBytes, lowered.MaxLines, lowered.MaxBlobBytes, lowered.MaxDuplicateEntries },
                Is.All.EqualTo(1), "a limit is at least one");
        });
    }

    #endregion

    #region Tools

    private static byte[] Lines(params string[] lines)
    {
        return Encoding.UTF8.GetBytes(string.Concat(lines.Select(line => line + "\n")));
    }

    #endregion
}
