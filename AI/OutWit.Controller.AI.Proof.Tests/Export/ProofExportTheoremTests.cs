using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The rule <c>theorem_missing</c>: every theorem the caller expects is declared in the export
/// as a theorem, under exactly that name.
/// </summary>
[TestFixture]
public sealed class ProofExportTheoremTests
{
    #region Rule Tests

    [Test]
    public void TheTheoremsOfTheBaseAreFoundTest()
    {
        var export = ProofExportSample.Base().Export;

        ProofExportRuns.Accepted(ProofExportRuns.Check(export, "pf1_true", "pf1_other", "pf1_slow"));
        ProofExportRuns.Accepted(ProofExportRuns.Check(export, "pf1_slow"));
        ProofExportRuns.Accepted(ProofExportRuns.Check(export, "pf1_slow", "pf1_slow"));
        ProofExportRuns.Accepted(ProofExportRuns.Check(export));
    }

    [TestCase("pf1_absent")]
    [TestCase("pf1_tru")]
    [TestCase("pf1_true_")]
    [TestCase("PF1_TRUE")]
    [TestCase("pf1_true.more")]
    [TestCase("more.pf1_true")]
    [TestCase("")]
    [TestCase(".")]
    [TestCase("pf1_true.")]
    [TestCase(".pf1_true")]
    public void ANameTheExportDoesNotDeclareIsMissingTest(string name)
    {
        var verdict = ProofExportRuns.Check(ProofExportSample.Base().Export, "pf1_true", name);

        ProofExportRuns.Refused(verdict, ProofExportCodes.THEOREM_MISSING, 0);
        Assert.That(verdict.Reason, Does.Contain("expected theorem 2").And.Contain($"'{name}'"));
    }

    [TestCase("pf1Rec", Description = "a definition")]
    [TestCase("pf1Opaque", Description = "an opaque constant")]
    [TestCase("propext", Description = "an axiom")]
    [TestCase("Nat", Description = "an inductive type")]
    [TestCase("Nat.succ", Description = "a constructor")]
    [TestCase("Nat.rec", Description = "a recursor")]
    [TestCase("Quot.mk", Description = "a constant of the quotient")]
    [TestCase("u", Description = "a name nothing is declared under")]
    public void AConstantThatIsNoTheoremIsMissingTest(string name)
    {
        ProofExportRuns.Refused(ProofExportRuns.Check(ProofExportSample.Base().Export, name), ProofExportCodes.THEOREM_MISSING, 0);
    }

    [Test]
    public void ATheoremWithANameOfSeveralPartsIsFoundByItsWholeNameTest()
    {
        var export = new ProofExportBuilder();
        var type = export.Sort(0);
        export.Theorem(export.Name("Marton.pfr_conjecture"), type, type);
        export.Theorem(export.Name("Marton.torsion.pfr"), type, type);

        ProofExportRuns.Accepted(ProofExportRuns.Check(export, "Marton.pfr_conjecture", "Marton.torsion.pfr"));
        ProofExportRuns.Refused(ProofExportRuns.Check(export, "Marton"), ProofExportCodes.THEOREM_MISSING, 0);
        ProofExportRuns.Refused(ProofExportRuns.Check(export, "Marton.torsion"), ProofExportCodes.THEOREM_MISSING, 0);
        ProofExportRuns.Refused(ProofExportRuns.Check(export, "pfr_conjecture"), ProofExportCodes.THEOREM_MISSING, 0);
        ProofExportRuns.Refused(ProofExportRuns.Check(export, "Marton.pfr"), ProofExportCodes.THEOREM_MISSING, 0);
    }

    [Test]
    public void ATheoremIsFoundHoweverItsNameIsSpelledTest()
    {
        // The name with a character that is no ASCII, written as it is in one export and as an escape in the other.
        var plain = new ProofExportBuilder();
        var type = plain.Sort(0);
        plain.Theorem(plain.Name("\u03B1.th\u00E9or\u00E8me"), type, type);
        var escaped = new ProofExportBuilder();
        escaped.Lines.Add("{\"in\":1,\"str\":{\"pre\":0,\"str\":\"\\u03b1\"}}");
        escaped.Lines.Add("{\"in\":2,\"str\":{\"pre\":1,\"str\":\"th\\u00e9or\\u00E8me\"}}");
        escaped.Lines.Add("{\"ie\":0,\"sort\":0}");
        escaped.Lines.Add("{\"thm\":{\"all\":[2],\"levelParams\":[],\"name\":2,\"type\":0,\"value\":0}}");

        ProofExportRuns.Accepted(ProofExportRuns.Check(plain, "\u03B1.th\u00E9or\u00E8me"));
        ProofExportRuns.Accepted(ProofExportRuns.Check(escaped, "\u03B1.th\u00E9or\u00E8me"));
        ProofExportRuns.Refused(ProofExportRuns.Check(escaped, "\u03B1.theoreme"), ProofExportCodes.THEOREM_MISSING, 0);
    }

    [Test]
    public void ANameWithANumberPartCannotBeAskedForTest()
    {
        var export = new ProofExportBuilder();
        var type = export.Sort(0);
        export.Theorem(export.Num(export.Name("lemma"), 1), type, type);
        export.Theorem(export.Str(export.Name("lemma"), "2"), type, type);

        ProofExportRuns.Refused(ProofExportRuns.Check(export, "lemma.1"), ProofExportCodes.THEOREM_MISSING, 0);
        ProofExportRuns.Accepted(ProofExportRuns.Check(export, "lemma.2"));
    }

    [Test]
    public void AnExportCutBeforeItsTheoremsIsRefusedTest()
    {
        var sample = ProofExportSample.Base();
        sample.Export.Lines.RemoveRange(sample.TrueLine, sample.Export.Lines.Count - sample.TrueLine);

        var verdict = ProofExportRuns.Check(sample.Export, [.. ProofExportSample.THEOREMS]);

        ProofExportRuns.Refused(verdict, ProofExportCodes.THEOREM_MISSING, 0);
        Assert.That(verdict.Reason, Does.Contain("expected theorem 1").And.Contain("'pf1_true'"));
    }

    [Test]
    public void AMissingTheoremComesAfterEveryRuleOfALineTest()
    {
        var export = ProofExportSample.Base().Export;
        export.Lines.Add("{\"widget\":1}");

        ProofExportRuns.Refused(ProofExportRuns.Check(export, "pf1_absent"), ProofExportCodes.JSON_INVALID, export.Lines.Count);
    }

    #endregion

    #region Expectation Tests

    [Test]
    public void SixtyFourTheoremsMayBeExpectedAndNoMoreTest()
    {
        var export = new ProofExportBuilder();
        var type = export.Sort(0);
        var names = Enumerable.Range(0, ProofExportLimits.THEOREMS + 1).Select(index => $"T.t{index}").ToArray();
        foreach (var name in names)
            export.Theorem(export.Name(name), type, type);

        var taken = ProofExportRuns.Check(export, names[..ProofExportLimits.THEOREMS]);
        var refused = ProofExportRuns.Check(export, names);

        ProofExportRuns.Accepted(taken);
        ProofExportRuns.Refused(refused, ProofExportCodes.THEOREM_MISSING, 0);
    }

    [Test]
    public void AnExpectedNameIsAtMostAThousandBytesTest()
    {
        var atBound = string.Join(".", Enumerable.Repeat("a", ProofExportLimits.THEOREM_NAME_BYTES / 2));
        var pastBound = atBound + ".b";
        var export = new ProofExportBuilder();
        var type = export.Sort(0);
        export.Theorem(export.Name(atBound), type, type);
        export.Theorem(export.Name(pastBound), type, type);

        var taken = ProofExportRuns.Check(export, atBound);
        var refused = ProofExportRuns.Check(export, pastBound);

        Assert.That(System.Text.Encoding.UTF8.GetByteCount(atBound), Is.EqualTo(ProofExportLimits.THEOREM_NAME_BYTES - 1));
        ProofExportRuns.Accepted(taken);
        ProofExportRuns.Refused(refused, ProofExportCodes.THEOREM_MISSING, 0);
    }

    [Test]
    public void ExpectationsNobodyCouldMeetAreARefusalAndNoExceptionTest()
    {
        var bytes = ProofExportSample.Base().Export.ToBytes();
        var huge = Enumerable.Range(0, 10_000).Select(index => new string('x', 2_000) + index).ToArray();

        var many = ProofExportRuns.Check(bytes, ProofExportRuns.Expect(bytes, huge));
        var nothing = ProofExportRuns.Check(bytes, new ProofExportExpectations { Theorems = null!, Bytes = bytes.Length });
        var empty = ProofExportRuns.Check(bytes, new ProofExportExpectations { Theorems = [null!], Bytes = bytes.Length });
        var broken = ProofExportRuns.Check(bytes, ProofExportRuns.Expect(bytes, "pf1_true\uD83D", "a\u202Eb\nc"));

        ProofExportRuns.Refused(many, ProofExportCodes.THEOREM_MISSING, 0);
        ProofExportRuns.Accepted(nothing);
        ProofExportRuns.Refused(empty, ProofExportCodes.THEOREM_MISSING, 0);
        ProofExportRuns.Refused(broken, ProofExportCodes.THEOREM_MISSING, 0);
    }

    #endregion
}
