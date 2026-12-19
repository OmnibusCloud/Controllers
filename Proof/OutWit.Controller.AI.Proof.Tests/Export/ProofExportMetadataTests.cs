using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The rule that an export holds no metadata node. The exporter strips the metadata of an
/// expression unless it is run with the option that writes it, and an export is made without
/// that option: a line of the kind <c>mdata</c> is not the canonical form. It is the refusal
/// <c>json_invalid</c> whatever it holds, with a reason that says how an export is made; the
/// same expression written without the node is accepted.
/// </summary>
[TestFixture]
public sealed class ProofExportMetadataTests
{
    #region Constants

    /// <summary>
    /// Metadata nodes, appended to the base: as the exporter's option writes one, and in shapes
    /// no exporter writes. <c>E</c> stands for the next expression of the base.
    /// </summary>
    private static readonly string[] NODES =
    [
        "{\"ie\":E,\"mdata\":{\"data\":{},\"expr\":0}}",
        "{\"ie\":E,\"mdata\":{\"data\":{\"k\":1},\"expr\":0}}",
        "{\"ie\":E,\"mdata\":{\"data\":{\"note\":[1,{\"deep\":\"x\"}]},\"expr\":0}}",
        // The node refers to itself, or binds another index than the next: it is refused as a node all the same.
        "{\"ie\":E,\"mdata\":{\"data\":{},\"expr\":E}}",
        "{\"ie\":E+1,\"mdata\":{\"data\":{},\"expr\":0}}",
        // Not the shape of a node.
        "{\"ie\":E,\"mdata\":{\"data\":[],\"expr\":0}}",
        "{\"ie\":E,\"mdata\":{\"data\":\"x\",\"expr\":0}}",
        "{\"ie\":E,\"mdata\":{\"expr\":0}}",
        "{\"ie\":E,\"mdata\":7}",
        "{\"ie\":E,\"mdata\":{\"data\":{\"k\":[[[[[[[[[[[[[[[[[[[[0]]]]]]]]]]]]]]]]]]]]},\"expr\":0}}"
    ];

    #endregion

    #region Rule Tests

    [Test]
    public void AMetadataNodeIsRefusedAtItsLineTest()
    {
        // A definition and a theorem whose value is a string literal under a metadata node.
        var export = new ProofExportBuilder();
        var sort = export.Sort(0);
        var literal = export.StrVal("text");
        var node = export.Mdata("{\"note\":[1,{\"deep\":\"x\"}]}", literal);
        var line = export.Lines.Count;
        export.Definition(export.Name("d"), sort, node);
        export.Theorem(export.Name("t"), sort, node);

        var verdict = ProofExportRuns.Check(export, "t");

        ProofExportRuns.Refused(verdict, ProofExportCodes.JSON_INVALID, line);
        HoldReason(verdict.Reason);
    }

    [Test]
    public void TheSameExpressionWithoutTheNodeIsAcceptedTest()
    {
        var export = new ProofExportBuilder();
        var sort = export.Sort(0);
        var literal = export.StrVal("text");
        export.Definition(export.Name("d"), sort, literal);
        export.Theorem(export.Name("t"), sort, literal);

        var verdict = ProofExportRuns.Check(export, "t");

        ProofExportRuns.Accepted(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.Expressions, Is.EqualTo(2));
            Assert.That(verdict.Constants, Is.EqualTo(2));
            Assert.That(verdict.Theorems, Is.EqualTo(1));
        });
    }

    [TestCaseSource(nameof(NODES))]
    public void AMetadataNodeIsRefusedWhateverItHoldsTest(string node)
    {
        var export = ProofExportSample.Base().Export;
        export.Lines.Add(ProofExportIndexTests.Fill(node, export));

        var verdict = ProofExportRuns.Check(export);

        ProofExportRuns.Refused(verdict, ProofExportCodes.JSON_INVALID, export.Lines.Count);
        HoldReason(verdict.Reason);
    }

    [Test]
    public void ANodeAmongTheLinesOfAnExportIsRefusedWhereItStandsTest()
    {
        // The second sample, with the value of its definition put under a node in the middle of
        // the export: every line before the node is taken, and nothing after it is read.
        var export = ProofExportSample.Other();
        var definition = export.Lines.FindIndex(line => line.StartsWith("{\"def\":", StringComparison.Ordinal));
        var next = export.Lines.Take(definition).Count(line => line.Contains("\"ie\":", StringComparison.Ordinal));
        export.Lines.Insert(definition, $"{{\"ie\":{next},\"mdata\":{{\"data\":{{}},\"expr\":0}}}}");
        export.Lines.Insert(definition + 1, "not a line at all");

        var verdict = ProofExportRuns.Check(export);

        ProofExportRuns.Refused(verdict, ProofExportCodes.JSON_INVALID, definition + 1);
        HoldReason(verdict.Reason);
    }

    #endregion

    #region Tools

    /// <summary>The reason names the node and says what to do about it.</summary>
    private static void HoldReason(string reason)
    {
        Assert.That(reason, Does.Contain("metadata node").And.Contain("without the exporter's option that writes metadata nodes"));
    }

    #endregion
}
