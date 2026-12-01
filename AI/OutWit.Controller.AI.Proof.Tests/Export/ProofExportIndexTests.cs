using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The rule <c>index_invalid</c>: every name, level and expression gets the next index of its
/// kind, once, and is used only after it is bound. The honest shape beside each refusal is the
/// base, which binds in order and looks only back.
/// </summary>
[TestFixture]
public sealed class ProofExportIndexTests
{
    #region Constants

    /// <summary>
    /// Lines that use an index nothing has bound yet, appended to the base. <c>N</c>, <c>L</c>
    /// and <c>E</c> stand for the next name, level and expression of the base; <c>+1</c> for
    /// the one after. Name 9 of the base (<c>u</c>) is bound and nothing is declared under it.
    /// </summary>
    private static readonly string[] USED_BEFORE_BOUND =
    [
        // An expression that refers to itself, or to one that follows it.
        "{\"app\":{\"arg\":E,\"fn\":0},\"ie\":E}",
        "{\"app\":{\"arg\":0,\"fn\":E+1},\"ie\":E}",
        "{\"ie\":E,\"lam\":{\"binderInfo\":\"default\",\"body\":E,\"name\":1,\"type\":0}}",
        "{\"forallE\":{\"binderInfo\":\"default\",\"body\":0,\"name\":1,\"type\":E},\"ie\":E}",
        "{\"forallE\":{\"binderInfo\":\"default\",\"body\":0,\"name\":N,\"type\":0},\"ie\":E}",
        "{\"ie\":E,\"letE\":{\"body\":0,\"name\":1,\"nondep\":false,\"type\":0,\"value\":E}}",
        "{\"ie\":E,\"proj\":{\"idx\":0,\"struct\":E,\"typeName\":1}}",
        "{\"ie\":E,\"proj\":{\"idx\":0,\"struct\":0,\"typeName\":N}}",
        "{\"ie\":E,\"mdata\":{\"data\":{},\"expr\":E}}",
        "{\"const\":{\"name\":N,\"us\":[]},\"ie\":E}",
        "{\"const\":{\"name\":1,\"us\":[0,L]},\"ie\":E}",
        "{\"ie\":E,\"sort\":L}",
        // A level, a name.
        "{\"il\":L,\"succ\":L}",
        "{\"il\":L,\"max\":[0,L]}",
        "{\"il\":L,\"imax\":[L,0]}",
        "{\"il\":L,\"param\":N}",
        "{\"in\":N,\"str\":{\"pre\":N,\"str\":\"self\"}}",
        "{\"in\":N,\"num\":{\"i\":1,\"pre\":N+1}}",
        // A declaration.
        "{\"axiom\":{\"isUnsafe\":false,\"levelParams\":[],\"name\":N,\"type\":0}}",
        "{\"axiom\":{\"isUnsafe\":false,\"levelParams\":[N],\"name\":1,\"type\":0}}",
        "{\"axiom\":{\"isUnsafe\":false,\"levelParams\":[],\"name\":9,\"type\":E}}",
        "{\"thm\":{\"all\":[N],\"levelParams\":[],\"name\":1,\"type\":0,\"value\":0}}",
        "{\"thm\":{\"all\":[9],\"levelParams\":[],\"name\":9,\"type\":0,\"value\":E}}",
        "{\"def\":{\"all\":[9],\"hints\":\"abbrev\",\"levelParams\":[],\"name\":9,\"safety\":\"safe\",\"type\":E,\"value\":0}}",
        "{\"opaque\":{\"all\":[9],\"isUnsafe\":false,\"levelParams\":[],\"name\":9,\"type\":0,\"value\":E}}",
        "{\"quot\":{\"kind\":\"type\",\"levelParams\":[],\"name\":N,\"type\":0}}",
        "{\"inductive\":{\"ctors\":[{\"cidx\":0,\"induct\":N,\"isUnsafe\":false,\"levelParams\":[],\"name\":1,\"numFields\":0,\"numParams\":0,\"type\":0}],\"recs\":[],\"types\":[]}}",
        "{\"inductive\":{\"ctors\":[],\"recs\":[{\"all\":[9],\"isUnsafe\":false,\"k\":false,\"levelParams\":[],\"name\":9,\"numIndices\":0,\"numMinors\":0,\"numMotives\":0,\"numParams\":0,\"rules\":[{\"ctor\":1,\"nfields\":0,\"rhs\":E}],\"type\":0}],\"types\":[]}}",
        "{\"inductive\":{\"ctors\":[],\"recs\":[],\"types\":[{\"all\":[1],\"ctors\":[N],\"isRec\":false,\"isReflexive\":false,\"isUnsafe\":false,\"levelParams\":[],\"name\":1,\"numIndices\":0,\"numNested\":0,\"numParams\":0,\"type\":0}]}}"
    ];

    /// <summary>Lines that bind another index than the next of their kind, appended to the base.</summary>
    private static readonly string[] BOUND_OUT_OF_ORDER =
    [
        "{\"in\":1,\"str\":{\"pre\":0,\"str\":\"again\"}}",
        "{\"in\":0,\"str\":{\"pre\":0,\"str\":\"anonymous\"}}",
        "{\"in\":N+1,\"str\":{\"pre\":0,\"str\":\"skipped\"}}",
        "{\"il\":0,\"succ\":0}",
        "{\"il\":L+1,\"succ\":L-1}",
        "{\"bvar\":77,\"ie\":0}",
        "{\"bvar\":77,\"ie\":E+1}",
        "{\"bvar\":77,\"ie\":18446744073709551615}"
    ];

    #endregion

    #region Rule Tests

    [TestCaseSource(nameof(USED_BEFORE_BOUND))]
    public void AnIndexUsedBeforeItIsBoundIsRefusedTest(string line)
    {
        HoldRefused(line);
    }

    [TestCaseSource(nameof(BOUND_OUT_OF_ORDER))]
    public void AnIndexBoundOutOfOrderOrTwiceIsRefusedTest(string line)
    {
        HoldRefused(line);
    }

    [Test]
    public void TheSameLinesWithIndicesAlreadyBoundAreTakenTest()
    {
        // The honest shape of the lines above: the next index of the kind, and only uses that look back.
        var export = ProofExportSample.Base().Export;
        var last = export.NextExpression - 1;
        var name = export.Str(0, "fresh");
        export.Lines.Add(Fill("{\"app\":{\"arg\":E-1,\"fn\":0},\"ie\":E}", export));
        export.Lines.Add($"{{\"axiom\":{{\"isUnsafe\":false,\"levelParams\":[{name}],\"name\":{name},\"type\":{last + 1}}}}}");

        var verdict = ProofExportRuns.Check(export);

        ProofExportRuns.Accepted(verdict);
        Assert.That(verdict.Expressions, Is.EqualTo(last + 2));
    }

    [Test]
    public void TwoExpressionsThatReferToEachOtherAreRefusedAtTheFirstTest()
    {
        var export = ProofExportSample.Base().Export;
        export.Lines.Add(Fill("{\"app\":{\"arg\":0,\"fn\":E+1},\"ie\":E}", export));
        export.Lines.Add(Fill("{\"app\":{\"arg\":0,\"fn\":E},\"ie\":E+1}", export));

        ProofExportRuns.Refused(ProofExportRuns.Check(export), ProofExportCodes.INDEX_INVALID, export.Lines.Count - 1);
    }

    [Test]
    public void TheReasonNamesTheIndexAndTheNextTest()
    {
        var export = ProofExportSample.Base().Export;
        export.Lines.Add(Fill("{\"ie\":E,\"sort\":L+5}", export));

        var verdict = ProofExportRuns.Check(export);

        Assert.That(verdict.Reason, Does.Contain($"level {export.NextLevel + 5}").And.Contain($"{export.NextLevel}"));
    }

    #endregion

    #region Tools

    private static void HoldRefused(string line)
    {
        var export = ProofExportSample.Base().Export;
        export.Lines.Add(Fill(line, export));

        ProofExportRuns.Refused(ProofExportRuns.Check(export), ProofExportCodes.INDEX_INVALID, export.Lines.Count);
    }

    /// <summary>Writes the next indices of an export into a line: <c>N</c>, <c>L</c>, <c>E</c>, with <c>+1</c>, <c>+5</c> or <c>-1</c> after them.</summary>
    internal static string Fill(string line, ProofExportBuilder export)
    {
        foreach (var (letter, next) in new[] { ("N", export.NextName), ("L", export.NextLevel), ("E", export.NextExpression) })
        {
            line = line.Replace($":{letter}+1", $":{next + 1}").Replace($":{letter}+5", $":{next + 5}").Replace($":{letter}-1", $":{next - 1}")
                .Replace($",{letter}]", $",{next}]").Replace($"[{letter},", $"[{next},").Replace($"[{letter}]", $"[{next}]").Replace($":{letter}", $":{next}");
        }

        return line;
    }

    #endregion
}
