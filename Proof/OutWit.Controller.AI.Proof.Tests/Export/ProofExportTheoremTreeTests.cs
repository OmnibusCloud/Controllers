using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The limits of the expected theorems: how many, how long a name, how many parts their names
/// have together, and that a name is well-formed text. A list within them finds its theorems; a
/// list past one of them finds nothing, and the refusal says which limit it broke. The list is
/// the submitter's, so a list made to confuse one expected name with another must not do so.
/// </summary>
[TestFixture]
public sealed class ProofExportTheoremTreeTests
{
    #region Constants

    /// <summary>The first parts of the long names: none is a first part of the short names the tests add.</summary>
    private const string FIRST_PARTS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    private const int LONG_NAMES = 32;
    private const int LONG_PARTS = 1_000;

    #endregion

    #region Parts Tests

    [Test]
    public void AListAtTheBoundOfPartsStillFindsItsTheoremsTest()
    {
        var names = LongNames(ProofExportLimits.THEOREM_PARTS - LONG_NAMES * LONG_PARTS);
        var export = Declaring(names);

        var verdict = ProofExportRuns.Check(export, names);

        Assert.That(Parts(names), Is.EqualTo(ProofExportLimits.THEOREM_PARTS));
        ProofExportRuns.Accepted(verdict);
        Assert.That(verdict.Theorems, Is.EqualTo(names.Length));
    }

    [Test]
    public void AListOnePartPastTheBoundFindsNothingAndSaysWhyTest()
    {
        // An export that declares every expected theorem, honestly: with one part too many in the
        // list, the list is the fault, and no line of the export is.
        var names = LongNames(ProofExportLimits.THEOREM_PARTS - LONG_NAMES * LONG_PARTS + 1);
        var export = Declaring(names);

        var verdict = ProofExportRuns.Check(export, names);

        Assert.That(Parts(names), Is.EqualTo(ProofExportLimits.THEOREM_PARTS + 1));
        ProofExportRuns.Refused(verdict, ProofExportCodes.THEOREM_MISSING, 0);
        Assert.That(verdict.Reason, Does.Contain($"{ProofExportLimits.THEOREM_PARTS} parts"));
    }

    [Test]
    public void ATheoremUnderAnotherNameIsNotCountedForAnExpectedOneTest()
    {
        // A list made so that the place of the name "w" in the tree is 32,768 places after the
        // place of "t". The export declares a theorem "w.thm" and no theorem "t.thm": the first
        // expected theorem is not declared, whatever else the list holds.
        string[] names = ["t.thm", .. LongNames(764), "u", "v", "w"];
        var export = new ProofExportBuilder();
        var type = export.Sort(0);
        export.Theorem(export.Name("w.thm"), type, type);

        var verdict = ProofExportRuns.Check(export, names);

        ProofExportRuns.Refused(verdict, ProofExportCodes.THEOREM_MISSING, 0);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.Reason, Does.Not.Contain("expected theorem 2"), "the first expected theorem, 't.thm', was never declared: it cannot be the second that is the first one missing");
            Assert.That(verdict.Reason, Does.Contain($"{ProofExportLimits.THEOREM_PARTS} parts"));
        });
    }

    [Test]
    public void PartsSharedByNamesAreCountedOnceTest()
    {
        // Sixty-four names that share all their parts but the last: 995 parts and 64 more.
        var stem = "s" + new string('.', LONG_PARTS - 6);
        var names = Enumerable.Range(0, ProofExportLimits.THEOREMS).Select(index => $"{stem}.{(char)('A' + index % 26)}{index / 26}").ToArray();
        var export = Declaring(names);

        var verdict = ProofExportRuns.Check(export, names);

        ProofExportRuns.Accepted(verdict);
        Assert.That(verdict.Theorems, Is.EqualTo(ProofExportLimits.THEOREMS));
    }

    [Test]
    public void TheLastPlaceOfTheTreeIsWhatANamesStateHasRoomForTest()
    {
        // A name of the export keeps its place in 15 bits, under the bit that says a constant was
        // declared under it: the last place is all 15, and the limit on the parts follows from it.
        Assert.Multiple(() =>
        {
            Assert.That(ProofExportTheorems.LAST, Is.EqualTo(0x7FFF));
            Assert.That(ProofExportTheorems.LAST & (ProofExportTheorems.LAST + 1), Is.Zero, "a mask of whole bits");
            Assert.That(ProofExportLimits.THEOREM_PARTS, Is.EqualTo(ProofExportTheorems.LAST - ProofExportTheorems.ROOT).And.EqualTo(32_766));
            Assert.That(ProofExportLimits.THEOREMS * (ProofExportLimits.THEOREM_NAME_BYTES + 1), Is.GreaterThan(ProofExportLimits.THEOREM_PARTS),
                "the other two limits do not keep a list below this one: a name of a thousand dots has a thousand and one parts");
        });
    }

    #endregion

    #region Limit Tests

    [Test]
    public void TheRefusalNamesTheLimitTheListBrokeTest()
    {
        var bytes = ProofExportSample.Tiny().ToBytes();
        var many = Enumerable.Range(0, ProofExportLimits.THEOREMS + 1).Select(index => $"t{index}").ToArray();
        var longName = new string('n', ProofExportLimits.THEOREM_NAME_BYTES + 1);
        var half = "half" + (char)0xD83D;
        var reversed = "pair" + (char)0xDE00 + (char)0xD83D;

        var tooMany = ProofExportRuns.Check(bytes, ProofExportRuns.Expect(bytes, many));
        var tooLong = ProofExportRuns.Check(bytes, ProofExportRuns.Expect(bytes, "A", longName));
        var noText = ProofExportRuns.Check(bytes, ProofExportRuns.Expect(bytes, "A", "B", half));
        var noPair = ProofExportRuns.Check(bytes, ProofExportRuns.Expect(bytes, reversed));
        var noName = ProofExportRuns.Check(bytes, ProofExportRuns.Expect(bytes, "A", null!));

        Assert.Multiple(() =>
        {
            foreach (var verdict in new[] { tooMany, tooLong, noText, noPair, noName })
                ProofExportRuns.Refused(verdict, ProofExportCodes.THEOREM_MISSING, 0);

            Assert.That(tooMany.Reason, Does.Contain($"more than {ProofExportLimits.THEOREMS} theorems"));
            Assert.That(tooLong.Reason, Does.Contain("expected theorem 2").And.Contain($"{ProofExportLimits.THEOREM_NAME_BYTES} bytes"));
            Assert.That(noText.Reason, Does.Contain("expected theorem 3").And.Contain("well-formed"));
            Assert.That(noPair.Reason, Does.Contain("expected theorem 1").And.Contain("well-formed"));
            Assert.That(noName.Reason, Does.Contain("expected theorem 2").And.Contain("no name"));
        });
    }

    [Test]
    public void ANameOfAWholeSurrogatePairIsWellFormedTest()
    {
        var name = "pair" + char.ConvertFromUtf32(0x1F600);
        var export = new ProofExportBuilder();
        var type = export.Sort(0);
        export.Theorem(export.Name(name), type, type);

        ProofExportRuns.Accepted(ProofExportRuns.Check(export, name));
    }

    #endregion

    #region Tools

    /// <summary>Thirty-two names of a thousand parts each (a letter and 999 empty parts), and one more of so many parts.</summary>
    private static string[] LongNames(int last)
    {
        return [.. Enumerable.Range(0, LONG_NAMES).Select(index => FIRST_PARTS[index] + new string('.', LONG_PARTS - 1)), FIRST_PARTS[LONG_NAMES] + new string('.', last - 1)];
    }

    private static int Parts(string[] names)
    {
        return names.Sum(name => name.Split('.').Length);
    }

    /// <summary>An export that declares a theorem under every name.</summary>
    private static ProofExportBuilder Declaring(string[] names)
    {
        var export = new ProofExportBuilder();
        var type = export.Sort(0);
        foreach (var name in names)
            export.Theorem(export.Name(name), type, type);

        return export;
    }

    #endregion
}
