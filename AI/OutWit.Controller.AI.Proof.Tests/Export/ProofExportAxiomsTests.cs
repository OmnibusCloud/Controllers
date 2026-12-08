using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The axioms an export uses, as the pre-check finds them in its one pass: an axiom it declares that a
/// constant expression of it refers to, wherever the expression stands and whenever it is bound; never an
/// axiom nothing refers to, never a constant that is no axiom; in ordinal order, with numbers in names kept;
/// none for a refused export; the union over a replay's copies; and twelve bytes, the part's text and two bits a name, whatever the export's size.
/// </summary>
[TestFixture]
public sealed class ProofExportAxiomsTests
{
    #region Use Tests

    [Test]
    public void AnAxiomAConstantExpressionRefersToIsUsedTest()
    {
        var (export, _) = Export(refer: ["propext", "Classical.choice"]);

        var verdict = ProofExportRuns.Check(export, "wit");

        Assert.That(verdict.AxiomsUsed, Is.EqualTo(new[] { "Classical.choice", "propext" }));
    }

    [Test]
    public void AnAxiomReferredToOnlyFromAnotherAxiomsTypeIsUsedTest()
    {
        var export = new ProofExportBuilder();
        var sort = export.Sort(0);
        var first = export.Name("First.ax");
        export.Axiom(first, sort);
        export.Axiom(export.Name("Second.ax"), export.Const(first));
        var theorem = export.Name("wit");
        export.Theorem(theorem, sort, sort);

        Assert.That(ProofExportRuns.Check(export, "wit").AxiomsUsed, Is.EqualTo(new[] { "First.ax" }));
    }

    [Test]
    public void AnAxiomNothingRefersToIsNotUsedTest()
    {
        var (export, _) = Export(refer: ["propext"]);

        var verdict = ProofExportRuns.Check(export, "wit");

        Assert.That(verdict.AxiomsUsed, Is.EqualTo(new[] { "propext" }), "Classical.choice and Quot.sound are declared, nothing refers to them");
    }

    [Test]
    public void AConstantThatIsNoAxiomIsNeverListedTest()
    {
        var (export, definition) = Export(refer: []);
        export.Theorem(export.Name("other"), export.Const(definition), export.Sort(0));

        Assert.That(ProofExportRuns.Check(export, "wit").AxiomsUsed, Is.Empty);
    }

    [Test]
    public void AReferenceBoundBeforeTheAxiomIsDeclaredCountsTest()
    {
        var export = new ProofExportBuilder();
        var sort = export.Sort(0);
        var name = export.Name("Early.ax");
        var reference = export.Const(name);
        export.Axiom(name, sort);
        export.Theorem(export.Name("wit"), reference, sort);

        Assert.That(ProofExportRuns.Check(export, "wit").AxiomsUsed, Is.EqualTo(new[] { "Early.ax" }));
    }

    [Test]
    public void ANumberInANameIsWrittenAsANumberTest()
    {
        var export = new ProofExportBuilder();
        var sort = export.Sort(0);
        var name = export.Str(export.Num(export.Name("Proj"), 12), "ax");
        export.Axiom(name, sort);
        export.Theorem(export.Name("wit"), export.Const(name), sort);

        Assert.That(ProofExportRuns.Check(export, "wit").AxiomsUsed, Is.EqualTo(new[] { "Proj.12.ax" }));
    }

    [Test]
    public void ARefusedExportListsNoAxiomsTest()
    {
        var (export, _) = Export(refer: ["propext"]);

        var verdict = ProofExportRuns.Check(export, "missing");

        Assert.Multiple(() =>
        {
            Assert.That(verdict.Verdict, Is.EqualTo(ProofExportCodes.THEOREM_MISSING));
            Assert.That(verdict.AxiomsUsed, Is.Null);
        });
    }

    #endregion

    #region List Tests

    [Test]
    public void TheListIsInOrdinalOrderEachOnceTest()
    {
        var axioms = Book(["b", "B", "a.z", "a"], refer: ["b", "B", "a.z", "a", "a", "b"]);

        Assert.That(axioms.Used(), Is.EqualTo(new[] { "B", "a", "a.z", "b" }));
    }

    [Test]
    public void ALongNameIsCutAndMarkedTest()
    {
        var name = string.Join('.', Enumerable.Repeat("part", 400));
        var used = Book([name], refer: [name]).Used();

        Assert.Multiple(() =>
        {
            Assert.That(used.Single(), Has.Length.EqualTo(ProofExportAxioms.MAX_NAME_CHARACTERS));
            Assert.That(used.Single(), Does.EndWith(ProofExportAxioms.CUT));
            Assert.That(used.Single(), Does.StartWith("part.part."));
        });
    }

    [Test]
    public void PastItsBoundTheListIsCutTest()
    {
        var names = Enumerable.Range(0, ProofExportAxioms.MAX_LISTED + 10).Select(index => $"ax{index:D5}").ToList();

        var used = Book(names, refer: names).Used();

        Assert.That(used, Is.EqualTo(names.Take(ProofExportAxioms.MAX_LISTED)));
    }

    #endregion

    #region Union Tests

    [Test]
    public void TheUnionOfTheCopiesIsWhatACertificateStatesTest()
    {
        var copies = new[]
        {
            Copy(ProofExportCodes.ACCEPTED, ["propext", "Classical.choice"]),
            Copy(ProofExportCodes.ACCEPTED, ["Quot.sound", "propext"])
        };

        Assert.That(ProofAxioms.UsedBy(copies), Is.EqualTo(new[] { "Classical.choice", "Quot.sound", "propext" }));
    }

    [Test]
    public void ACopyWithoutAnAcceptedPrecheckAddsNothingTest()
    {
        var copies = new[]
        {
            Copy(ProofExportCodes.ACCEPTED, ["propext"]),
            Copy(ProofExportCodes.THEOREM_MISSING, null),
            new ProofVerificationResultData { Verification = ProofResultWords.COMPARE }
        };

        Assert.That(ProofAxioms.UsedBy(copies), Is.EqualTo(new[] { "propext" }));
    }

    #endregion

    #region Memory Tests

    [Test]
    [NonParallelizable]
    public void ANameCostsTwelveBytesItsTextAndTwoBitsTest()
    {
        const int names = 2_000_000;
        var texts = Enumerable.Range(0, 1_000).Select(index => System.Text.Encoding.UTF8.GetBytes($"part{index}")).ToArray();
        long text = 0;

        // What this thread allocates: everything the axioms keep, and nothing they let go but the small arrays of their blocks.
        var before = GC.GetAllocatedBytesForCurrentThread();
        var axioms = new ProofExportAxioms();
        for (var name = 1; name < names; name++)
        {
            var part = texts[name % texts.Length];
            text += part.Length;
            axioms.Text((ulong)(name / 2), part);
            axioms.Bind();
            if (name % 3 == 0)
                axioms.Refer((ulong)name);

            if (name % 5 == 0)
                axioms.Declare((ulong)name);
        }

        var after = GC.GetAllocatedBytesForCurrentThread();
        TestContext.Out.WriteLine($"{names} names, {text} bytes of their parts: {after - before} bytes allocated, {(after - before - text) / (double)names:F2} a name beside the text");
        Assert.Multiple(() =>
        {
            Assert.That(axioms.TextBytes, Is.EqualTo(text));
            Assert.That(after - before, Is.LessThanOrEqualTo(names * 12L + names / 4L + text + (1L << 20)));
        });
        GC.KeepAlive(axioms);
    }

    #endregion

    #region Tools

    private static ProofVerificationResultData Copy(string verdict, List<string>? axioms)
    {
        return new ProofVerificationResultData
        {
            Verification = ProofResultWords.COMPARE,
            Precheck = new ProofExportCheckData { Verdict = verdict, AxiomsUsed = axioms }
        };
    }

    /// <summary>An export with the three standard axioms, a definition, and a theorem whose type refers to the axioms named.</summary>
    private static (ProofExportBuilder Export, long Definition) Export(IReadOnlyList<string> refer)
    {
        var export = new ProofExportBuilder();
        var sort = export.Sort(0);
        var axioms = new Dictionary<string, long>();
        foreach (var axiom in ProofAxioms.STANDARD)
        {
            axioms[axiom] = export.Name(axiom);
            export.Axiom(axioms[axiom], sort);
        }

        var definition = export.Name("witDef");
        export.Definition(definition, sort, sort);
        var type = sort;
        foreach (var axiom in refer)
            type = export.App(type, export.Const(axioms[axiom]));

        export.Theorem(export.Name("wit"), type, sort);
        return (export, definition);
    }

    /// <summary>Axioms bound by their dotted names, as the reader binds them, and the references to some.</summary>
    private static ProofExportAxioms Book(IReadOnlyList<string> declare, IReadOnlyList<string> refer)
    {
        var axioms = new ProofExportAxioms();
        var bound = new Dictionary<string, ulong> { [""] = 0 };
        foreach (var name in declare.Concat(refer))
        {
            var prefix = "";
            foreach (var part in name.Split('.'))
            {
                var full = prefix.Length == 0 ? part : prefix + "." + part;
                if (!bound.ContainsKey(full))
                {
                    axioms.Text(bound[prefix], System.Text.Encoding.UTF8.GetBytes(part));
                    axioms.Bind();
                    bound[full] = (ulong)bound.Count;
                }

                prefix = full;
            }
        }

        foreach (var name in declare)
            axioms.Declare(bound[name]);

        foreach (var name in refer)
            axioms.Refer(bound[name]);

        return axioms;
    }

    #endregion
}
