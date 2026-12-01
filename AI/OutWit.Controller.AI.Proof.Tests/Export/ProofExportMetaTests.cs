using System.Text;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The rule <c>meta_invalid</c>: the first line is the meta object as the exporter writes it,
/// of the exporter <c>lean4export</c>, a format of the line 3.1, and the Lean build expected.
/// And the look at the first line alone, which gives the verdict the whole check gives it.
/// </summary>
[TestFixture]
public sealed class ProofExportMetaTests
{
    #region Constants

    private const string GITHASH = ProofExportBuilder.GITHASH;
    private const string OTHER_GITHASH = "eb6cafb7290e8bd5f2937522d8d804f58f02bafc";

    private static readonly string[] BROKEN =
    [
        // Another exporter, another format, another Lean build.
        ProofExportBuilder.Meta(exporter: "lean5export"),
        ProofExportBuilder.Meta(format: "3.2.0"),
        ProofExportBuilder.Meta(format: "9.0.0"),
        ProofExportBuilder.Meta(format: "3.10.0"),
        ProofExportBuilder.Meta(format: "3.1"),
        ProofExportBuilder.Meta(format: "3.1."),
        ProofExportBuilder.Meta(format: "3.1.x"),
        ProofExportBuilder.Meta(format: "3.1.0-rc1"),
        ProofExportBuilder.Meta(lean: "4.35.0"),
        ProofExportBuilder.Meta(githash: OTHER_GITHASH),
        // Not the object the exporter writes.
        "{\"in\":1,\"str\":{\"pre\":0,\"str\":\"Nat\"}}",
        "{\"meta\":{\"exporter\":{\"name\":\"lean4export\",\"version\":\"3.1.0\"},\"format\":{\"version\":\"3.1.0\"},\"lean\":{\"version\":\"4.36.0\",\"githash\":\"" + GITHASH + "\"}}}",
        "{\"meta\":{\"format\":{\"version\":\"3.1.0\"},\"exporter\":{\"name\":\"lean4export\",\"version\":\"3.1.0\"},\"lean\":{\"githash\":\"" + GITHASH + "\",\"version\":\"4.36.0\"}}}",
        "{\"meta\":{\"exporter\":{\"name\":\"lean4export\"},\"format\":{\"version\":\"3.1.0\"},\"lean\":{\"githash\":\"" + GITHASH + "\",\"version\":\"4.36.0\"}}}",
        "{\"meta\":{\"exporter\":{\"name\":\"lean4export\",\"version\":\"3.1.0\"},\"format\":{\"version\":\"3.1.0\"},\"lean\":{\"githash\":\"" + GITHASH + "\",\"version\":\"4.36.0\"},\"more\":1}}",
        "{\"meta\":{\"exporter\":{\"name\":\"lean4export\",\"version\":\"3.1.0\"},\"format\":{\"version\":\"3.1.0\"},\"lean\":{\"githash\":\"" + GITHASH + "\",\"version\":\"4.36.0\"}},\"more\":1}",
        "{\"meta\":{\"exporter\":{\"name\":\"lean4export\",\"version\":\"3.1.0\"},\"format\":{\"version\":\"3.1.0\",\"version\":\"3.1.0\"},\"lean\":{\"githash\":\"" + GITHASH + "\",\"version\":\"4.36.0\"}}}",
        "{\"meta\":{\"exporter\":{\"name\":\"lean4export\",\"version\":\"3.1.0\"},\"format\":{\"version\":3.1},\"lean\":{\"githash\":\"" + GITHASH + "\",\"version\":\"4.36.0\"}}}",
        "{\"meta\":{\"exporter\":{\"name\":\"lean4\\u0065xport\",\"version\":\"3.1.0\"},\"format\":{\"version\":\"3.1.0\"},\"lean\":{\"githash\":\"" + GITHASH + "\",\"version\":\"4.36.0\"}}}",
        "{\"met\\u0061\":{\"exporter\":{\"name\":\"lean4export\",\"version\":\"3.1.0\"},\"format\":{\"version\":\"3.1.0\"},\"lean\":{\"githash\":\"" + GITHASH + "\",\"version\":\"4.36.0\"}}}",
        ProofExportBuilder.Meta() + "{}",
        ProofExportBuilder.Meta()[..^1],
        "[" + ProofExportBuilder.Meta() + "]",
        "",
        "meta",
        "{\"meta\":\"a first line with a blank inside a string only\"}",
        // A value that cannot be shown and stored as it is.
        ProofExportBuilder.Meta(exporterVersion: ""),
        ProofExportBuilder.Meta(exporterVersion: "3.1.0 beta"),
        ProofExportBuilder.Meta(exporterVersion: new string('1', ProofExportLimits.META_CHARACTERS + 1)),
        ProofExportBuilder.Meta(exporterVersion: "3.1.\u00e9")
    ];

    private static readonly string[] HONEST =
    [
        ProofExportBuilder.Meta(),
        ProofExportBuilder.Meta(format: "3.1.7"),
        ProofExportBuilder.Meta(format: "3.1.12"),
        ProofExportBuilder.Meta(exporterVersion: "0.0.1-dev+build.5"),
        ProofExportBuilder.Meta(exporterVersion: new string('1', ProofExportLimits.META_CHARACTERS))
    ];

    #endregion

    #region Rule Tests

    [TestCaseSource(nameof(BROKEN))]
    public void AFirstLineThatIsNotTheMetaLineIsRefusedTest(string first)
    {
        var export = ProofExportSample.Tiny();
        export.Lines[0] = first;

        var verdict = ProofExportRuns.Check(export);

        ProofExportRuns.Refused(verdict, ProofExportCodes.META_INVALID, 1);
    }

    [TestCaseSource(nameof(HONEST))]
    public void TheMetaLineOfTheExporterIsTakenTest(string first)
    {
        var export = ProofExportSample.Tiny();
        export.Lines[0] = first;

        ProofExportRuns.Accepted(ProofExportRuns.Check(export));
    }

    [Test]
    public void AFirstLineThatIsNoUtf8IsRefusedTest()
    {
        var bytes = ProofExportSample.Tiny().ToBytes();
        bytes[10] = 0xFF;

        ProofExportRuns.Refused(ProofExportRuns.Check(bytes), ProofExportCodes.META_INVALID, 1);
    }

    [Test]
    public void AnEmptyExportIsRefusedTest()
    {
        var verdict = ProofExportRuns.Check([]);

        ProofExportRuns.Refused(verdict, ProofExportCodes.META_INVALID, 0);
        Assert.That(verdict.Sha256, Is.EqualTo("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"), "the digest of no bytes");
    }

    [Test]
    public void ALeanBuildNobodyExpectsAnythingOfIsTakenTest()
    {
        var export = ProofExportSample.Tiny();
        export.Lines[0] = ProofExportBuilder.Meta(lean: "4.35.0", githash: OTHER_GITHASH);
        var bytes = export.ToBytes();

        var unheld = ProofExportRuns.Check(bytes, new ProofExportExpectations { Bytes = bytes.Length });
        var versionOnly = ProofExportRuns.Check(bytes, new ProofExportExpectations { Lean = "4.35.0", Bytes = bytes.Length });
        var hashOnly = ProofExportRuns.Check(bytes, new ProofExportExpectations { LeanGithash = GITHASH, Bytes = bytes.Length });

        ProofExportRuns.Accepted(unheld);
        ProofExportRuns.Accepted(versionOnly);
        ProofExportRuns.Refused(hashOnly, ProofExportCodes.META_INVALID, 1);
    }

    [Test]
    public void TheReasonNamesWhatDiffersAndNoMoreThanATokenTest()
    {
        var export = ProofExportSample.Tiny();
        export.Lines[0] = ProofExportBuilder.Meta(lean: "4.35.0");
        var bytes = export.ToBytes();
        var expected = new ProofExportExpectations { Lean = new string('9', 500) + "\u202e\n", Bytes = bytes.Length };

        var verdict = ProofExportRuns.Check(bytes, expected);

        ProofExportRuns.Refused(verdict, ProofExportCodes.META_INVALID, 1);
        Assert.That(verdict.Reason, Does.Contain("'4.35.0'").And.Contain("...'"));
    }

    #endregion

    #region Look Tests

    [Test]
    public void TheLookGivesTheFieldsOfTheLineTest()
    {
        var bytes = ProofExportSample.Base().Export.ToBytes();

        var meta = ProofExportPrecheck.ReadMeta(new MemoryStream(bytes), ProofExportRuns.Expect(bytes));

        Assert.Multiple(() =>
        {
            Assert.That(meta.IsAccepted, Is.True, meta.Reason);
            Assert.That(meta.Verdict, Is.EqualTo(ProofExportCodes.ACCEPTED));
            Assert.That(meta.Reason, Is.Empty);
            Assert.That(meta.Exporter, Is.EqualTo("lean4export"));
            Assert.That(meta.ExporterVersion, Is.EqualTo("3.1.0"));
            Assert.That(meta.Format, Is.EqualTo("3.1.0"));
            Assert.That(meta.Lean, Is.EqualTo(ProofExportBuilder.LEAN));
            Assert.That(meta.LeanGithash, Is.EqualTo(GITHASH));
        });
    }

    [Test]
    public void TheLookKeepsTheFieldsOfAMetaLineOfAnotherBuildTest()
    {
        var bytes = Encoding.UTF8.GetBytes(ProofExportBuilder.Meta(lean: "4.35.0", githash: OTHER_GITHASH) + "\n");

        var meta = ProofExportPrecheck.ReadMeta(new MemoryStream(bytes), ProofExportRuns.Expect(bytes));

        Assert.Multiple(() =>
        {
            Assert.That(meta.Verdict, Is.EqualTo(ProofExportCodes.META_INVALID));
            ProofExportRuns.HoldReason(meta.Reason);
            Assert.That(meta.Lean, Is.EqualTo("4.35.0"));
            Assert.That(meta.LeanGithash, Is.EqualTo(OTHER_GITHASH));
            Assert.That(meta.Exporter, Is.EqualTo("lean4export"));
        });
    }

    [TestCaseSource(nameof(BROKEN))]
    [TestCaseSource(nameof(HONEST))]
    public void TheLookGivesTheVerdictTheCheckGivesTheFirstLineTest(string first)
    {
        var export = ProofExportSample.Tiny();
        export.Lines[0] = first;
        var bytes = export.ToBytes();

        var whole = ProofExportRuns.Check(bytes);
        var meta = ProofExportPrecheck.ReadMeta(new MemoryStream(bytes), ProofExportRuns.Expect(bytes));

        Assert.Multiple(() =>
        {
            Assert.That(meta.Verdict, Is.EqualTo(whole.Verdict));
            Assert.That(meta.Reason, Is.EqualTo(whole.Reason));
            if (!meta.IsAccepted && meta.Exporter.Length == 0)
                Assert.That(new[] { meta.ExporterVersion, meta.Format, meta.Lean, meta.LeanGithash }, Is.All.Empty, "a line that is no meta object gives no value");
        });
    }

    [Test]
    public void TheLookReadsNoMoreThanItsFirstBlockTest()
    {
        // An export without an end: the look must come back after the first line.
        var line = Encoding.UTF8.GetBytes("{\"bvar\":0,\"ie\":0}\n");
        var stream = new ProofPiecesStream(Endless(Encoding.UTF8.GetBytes(ProofExportBuilder.Meta() + "\n"), line));

        var meta = ProofExportPrecheck.ReadMeta(stream, new ProofExportExpectations());

        Assert.Multiple(() =>
        {
            Assert.That(meta.IsAccepted, Is.True, meta.Reason);
            Assert.That(stream.BytesRead, Is.LessThanOrEqualTo(64 * 1024), "one block of the reader");
            Assert.That(stream.Closed, Is.False, "the stream is the caller's");
        });
    }

    [Test]
    public void AFirstLineLongerThanALineMayBeIsNotReadTest()
    {
        var limits = new ProofExportLimits { MaxLineBytes = 1_000 };
        var stream = new ProofPiecesStream(Endless([], Encoding.UTF8.GetBytes(new string('x', 4_096))));

        var meta = ProofExportPrecheck.ReadMeta(stream, new ProofExportExpectations(), limits);

        Assert.Multiple(() =>
        {
            Assert.That(meta.Verdict, Is.EqualTo(ProofExportCodes.LINE_TOO_LONG));
            ProofExportRuns.HoldReason(meta.Reason);
            Assert.That(stream.BytesRead, Is.LessThanOrEqualTo(64 * 1024));
        });
    }

    [Test]
    public void TheLookAtAnEmptyExportIsARefusalTest()
    {
        var meta = ProofExportPrecheck.ReadMeta(new MemoryStream(), new ProofExportExpectations());

        Assert.That(meta.Verdict, Is.EqualTo(ProofExportCodes.META_INVALID));
        ProofExportRuns.HoldReason(meta.Reason);
    }

    #endregion

    #region Tools

    private static IEnumerable<ReadOnlyMemory<byte>> Endless(byte[] first, byte[] then)
    {
        yield return first;
        while (true)
            yield return then;
    }

    #endregion
}
