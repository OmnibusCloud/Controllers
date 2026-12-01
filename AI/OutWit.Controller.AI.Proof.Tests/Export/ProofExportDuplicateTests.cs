using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The rule <c>entry_duplicate</c>: no name, level or expression is written twice, and no
/// constant is declared twice. Every kind of entry is refused when it repeats, taken when it
/// stands once, and taken beside the entries nearest to it: the rule compares the entries
/// themselves, so nothing but the same entry is a repeat.
/// </summary>
[TestFixture]
public sealed class ProofExportDuplicateTests
{
    #region Constants

    private const ulong INLINE_LIMIT = 1UL << 28;

    /// <summary>One entry of every kind and size of key chain; the flag asks for it once more.</summary>
    private static readonly (string Name, Action<ProofExportBuilder, bool> Write)[] ENTRIES =
    [
        ("a name of no bytes", (b, again) => b.Str(0, "", again)),
        ("a name of three bytes", (b, again) => b.Str(0, "abc", again)),
        ("a name of four bytes", (b, again) => b.Str(0, "abcd", again)),
        ("a name of seven bytes under a name", (b, again) => b.Str(b.Str(0, "pre"), "abcdefg", again)),
        ("a name that is no ASCII", (b, again) => b.Str(0, "\u03B1\u03B2", again)),
        ("a numbered name", (b, again) => b.Num(0, 7, again)),
        ("a name with a number that fills 64 bits", (b, again) => b.Num(0, ulong.MaxValue, again)),
        ("a successor", (b, again) => b.Succ(0, again)),
        ("a maximum", (b, again) => b.Max(0, b.Succ(0), again)),
        ("an impredicative maximum", (b, again) => b.Imax(0, b.Succ(0), again)),
        ("a level parameter", (b, again) => b.Param(b.Str(0, "u"), again)),
        ("a bound variable", (b, again) => b.Bvar(3, again)),
        ("a bound variable at the largest number written as it is", (b, again) => b.Bvar(INLINE_LIMIT - 1, again)),
        ("a bound variable at the first number written as a chain", (b, again) => b.Bvar(INLINE_LIMIT, again)),
        ("a sort", (b, again) => b.Sort(0, again)),
        ("a constant without levels", (b, again) => Constant(b, again)),
        ("a constant with a level", (b, again) => Constant(b, again, 0)),
        ("a constant with three levels", (b, again) => Constant(b, again, 0, b.Succ(0), 0)),
        ("an application", (b, again) => b.App(b.Sort(0), b.Bvar(0), again)),
        ("a lambda", (b, again) => b.Lam(b.Str(0, "x"), b.Sort(0), b.Bvar(0), "default", again)),
        ("an arrow", (b, again) => b.Forall(b.Str(0, "x"), b.Sort(0), b.Bvar(0), "strictImplicit", again)),
        ("a let", (b, again) => b.Let(b.Str(0, "x"), b.Sort(0), b.Bvar(0), b.Bvar(1), false, again)),
        ("a projection", (b, again) => b.Proj(b.Str(0, "S"), 2, b.Bvar(0), again)),
        ("a projection of a field past 32 bits", (b, again) => b.Proj(b.Str(0, "S"), 1UL << 40, b.Bvar(0), again)),
        ("a literal of one digit", (b, again) => b.NatVal("7", again)),
        ("a literal of forty digits", (b, again) => b.NatVal(new string('9', 40), again)),
        ("an empty string", (b, again) => b.StrVal("", again)),
        ("a string", (b, again) => b.StrVal("say \"hi\"\n", again)),
        ("a metadata node", (b, again) => b.Mdata("{\"k\":[1,2]}", b.Bvar(0), again))
    ];

    /// <summary>Entries that differ in one thing only: each line is a set that must be taken whole.</summary>
    private static readonly (string Name, Action<ProofExportBuilder> Write)[] NEAR =
    [
        ("an application and its mirror", b => { b.App(b.Sort(0), b.Bvar(0)); b.App(b.Bvar(0), b.Sort(0)); }),
        ("a lambda and an arrow of the same parts", b => { b.Lam(b.Str(0, "x"), b.Sort(0), b.Bvar(0)); b.Forall(b.Str(0, "x"), b.Sort(0), b.Bvar(0)); }),
        ("a lambda under every binder mark", b => { foreach (var mark in new[] { "default", "implicit", "instImplicit", "strictImplicit" }) b.Lam(b.Str(0, "x"), b.Sort(0), b.Bvar(0), mark); }),
        ("lambdas that differ in the name, the type or the body", b => { b.Lam(b.Str(0, "x"), b.Sort(0), b.Bvar(0)); b.Lam(b.Str(0, "y"), b.Sort(0), b.Bvar(0)); b.Lam(b.Str(0, "x"), b.Bvar(0), b.Bvar(0)); b.Lam(b.Str(0, "x"), b.Sort(0), b.Sort(0)); }),
        ("a let, dependent and not", b => { b.Let(b.Str(0, "x"), b.Sort(0), b.Bvar(0), b.Bvar(1)); b.Let(b.Str(0, "x"), b.Sort(0), b.Bvar(0), b.Bvar(1), nondep: true); }),
        ("lets that differ in the value or the body", b => { b.Let(b.Str(0, "x"), b.Sort(0), b.Bvar(0), b.Bvar(1)); b.Let(b.Str(0, "x"), b.Sort(0), b.Bvar(1), b.Bvar(1)); b.Let(b.Str(0, "x"), b.Sort(0), b.Bvar(0), b.Bvar(0)); }),
        ("a maximum, its mirror and the impredicative one", b => { var one = b.Succ(0); b.Max(0, one); b.Max(one, 0); b.Imax(0, one); b.Imax(one, 0); }),
        ("a successor and a parameter of the same index", b => { b.Str(0, "u"); b.Succ(0); b.Param(1); b.Succ(1); }),
        ("constants that differ in their levels", b => { var one = b.Succ(0); var c = b.Str(0, "c"); b.Const(c); b.Const(c, 0); b.Const(c, one); b.Const(c, 0, 0); b.Const(c, 0, one); b.Const(c, one, 0); b.Const(c, 0, 0, 0); }),
        ("a constant after one whose levels start with its own", b => { var one = b.Succ(0); var c = b.Str(0, "c"); b.Const(c, 0, one, 0); b.Const(c, 0, one); b.Const(c, 0); b.Const(c); }),
        ("constants of two names", b => { b.Const(b.Str(0, "c"), 0); b.Const(b.Str(0, "d"), 0); }),
        ("names that start alike", b => { b.Str(0, "ab"); b.Str(0, "abc"); b.Str(0, "abcd"); b.Str(0, "abcde"); b.Str(0, "abcdef"); b.Str(0, "abcdefg"); b.Str(0, "abc\0"); }),
        ("a name after a longer one that starts with it", b => { b.Str(0, "abcdefghi"); b.Str(0, "abcdef"); b.Str(0, "abc"); b.Str(0, ""); b.StrVal("abcdefghi"); b.StrVal("abcdef"); b.NatVal("123456"); b.NatVal("123"); }),
        ("metadata after one whose data starts with its own", b => { b.Mdata("{\"k\":12}", b.Bvar(0)); b.Mdata("{\"k\":1}", b.Bvar(0)); }),
        ("one part under two names", b => { var first = b.Str(0, "a"); var second = b.Str(0, "b"); b.Str(first, "part"); b.Str(second, "part"); b.Num(first, 1); b.Num(second, 1); }),
        ("a text part and a number part that read alike", b => { b.Str(0, "7"); b.Num(0, 7); }),
        ("a name, a string and a number literal of the same text", b => { b.Str(0, "12"); b.StrVal("12"); b.NatVal("12"); b.NatVal("120"); b.StrVal("120"); }),
        ("strings that differ in a blank", b => { b.StrVal(""); b.StrVal(" "); b.StrVal("  "); b.StrVal("\0"); }),
        ("bound variables around the largest number written as it is", b => { b.Bvar(INLINE_LIMIT - 1); b.Bvar(INLINE_LIMIT); b.Bvar(INLINE_LIMIT + 1); }),
        ("large numbers that differ in their low, middle or high bits", b => { var n = (1UL << 40) + 5; b.Bvar(n); b.Bvar(n + 1); b.Bvar(n + 256); b.Bvar(n + (1UL << 63)); b.Bvar(ulong.MaxValue); }),
        ("projections that differ in the field, the structure or the expression", b => { b.Proj(b.Str(0, "S"), 0, b.Bvar(0)); b.Proj(b.Str(0, "S"), 1, b.Bvar(0)); b.Proj(b.Str(0, "T"), 0, b.Bvar(0)); b.Proj(b.Str(0, "S"), 0, b.Bvar(1)); }),
        ("metadata that differs in the data or the expression", b => { b.Mdata("{\"k\":1}", b.Bvar(0)); b.Mdata("{\"k\":2}", b.Bvar(0)); b.Mdata("{\"k\":1}", b.Bvar(1)); }),
        ("a sort and a successor of the same level", b => { b.Sort(0); b.Succ(0); b.Bvar(0); })
    ];

    #endregion

    #region Entry Tests

    [TestCaseSource(nameof(EntryNames))]
    public void AnEntryWrittenTwiceIsRefusedAtTheSecondTest(string name)
    {
        var write = ENTRIES.Single(entry => entry.Name == name).Write;
        var export = new ProofExportBuilder();
        write(export, false);
        write(export, true);

        var verdict = ProofExportRuns.Check(export);

        ProofExportRuns.Refused(verdict, ProofExportCodes.ENTRY_DUPLICATE, export.Lines.Count);
    }

    [TestCaseSource(nameof(EntryNames))]
    public void TheSameEntryWrittenOnceIsTakenTest(string name)
    {
        var export = new ProofExportBuilder();
        ENTRIES.Single(entry => entry.Name == name).Write(export, false);

        var verdict = ProofExportRuns.Check(export);

        ProofExportRuns.Accepted(verdict);
        Assert.That(verdict.DuplicatesChecked, Is.True);
    }

    [TestCaseSource(nameof(NearNames))]
    public void EntriesThatDifferInOneThingAreNoRepeatsTest(string name)
    {
        var export = new ProofExportBuilder();
        NEAR.Single(near => near.Name == name).Write(export);

        var verdict = ProofExportRuns.Check(export);

        ProofExportRuns.Accepted(verdict);
        Assert.That(verdict.DuplicatesChecked, Is.True);
    }

    [Test]
    public void EveryEntryOfEveryKindTogetherIsTakenTest()
    {
        var export = new ProofExportBuilder();
        foreach (var (_, write) in ENTRIES)
            write(export, false);
        foreach (var (_, write) in NEAR)
            write(export);

        ProofExportRuns.Accepted(ProofExportRuns.Check(export));
    }

    [Test]
    public void AnEntrySpelledAnotherWayIsStillARepeatTest()
    {
        // The same name, once plainly and once with an escape: one entry, written twice.
        var export = new ProofExportBuilder();
        export.Lines.Add("{\"in\":1,\"str\":{\"pre\":0,\"str\":\"abc\"}}");
        export.Lines.Add("{\"in\":2,\"str\":{\"pre\":0,\"str\":\"\\u0061bc\"}}");

        ProofExportRuns.Refused(ProofExportRuns.Check(export), ProofExportCodes.ENTRY_DUPLICATE, 3);
    }

    [Test]
    public void ARepeatFarFromItsFirstIsFoundTest()
    {
        var export = new ProofExportBuilder();
        var name = export.Str(0, "x");
        var type = export.Sort(0);
        var first = export.Lam(name, type, export.Bvar(0));
        var current = first;
        for (var index = 0; index < 5_000; index++)
            current = export.App(current, export.Bvar((ulong)index + 10));
        export.Lam(name, type, export.Bvar(0), again: true);

        ProofExportRuns.Refused(ProofExportRuns.Check(export), ProofExportCodes.ENTRY_DUPLICATE, export.Lines.Count);
    }

    #endregion

    #region Declaration Tests

    [Test]
    public void ADeclarationLineTwiceIsRefusedTest()
    {
        var sample = ProofExportSample.Base();
        sample.Export.Lines.Add(sample.Export.Lines[sample.TrueLine]);

        ProofExportRuns.Refused(ProofExportRuns.Check(sample.Export), ProofExportCodes.ENTRY_DUPLICATE, sample.Export.Lines.Count);
    }

    [Test]
    public void TwoConstantsUnderOneNameAreRefusedTest()
    {
        var export = new ProofExportBuilder();
        var name = export.Name("twice");
        var type = export.Sort(0);
        export.Axiom(name, type);
        export.Definition(name, type, type);

        var verdict = ProofExportRuns.Check(export);

        ProofExportRuns.Refused(verdict, ProofExportCodes.ENTRY_DUPLICATE, export.Lines.Count);
        Assert.That(verdict.Reason, Does.Contain($"name {name}"));
    }

    [Test]
    public void AConstructorUnderTheNameOfItsTypeIsRefusedTest()
    {
        var export = new ProofExportBuilder();
        var name = export.Name("T");
        var type = export.Sort(0);
        export.Inductive(name, type, [(name, type)], export.Name("T.rec"), type, [type]);

        ProofExportRuns.Refused(ProofExportRuns.Check(export), ProofExportCodes.ENTRY_DUPLICATE, export.Lines.Count);
    }

    #endregion

    #region Left Out Tests

    [Test]
    public void PastTheEntriesTheRuleCoversARepeatIsNotLookedForAndTheVerdictSaysSoTest()
    {
        var limits = new ProofExportLimits { MaxDuplicateEntries = 10 };
        var early = Repeats(after: 5);
        var late = Repeats(after: 10);

        var refused = ProofExportRuns.Check(early, limits: limits);
        var accepted = ProofExportRuns.Check(late, limits: limits);

        ProofExportRuns.Refused(refused, ProofExportCodes.ENTRY_DUPLICATE, 8);
        ProofExportRuns.Accepted(accepted);
        Assert.That(accepted.DuplicatesChecked, Is.False);
    }

    [Test]
    public void AnExportLargerThanStatedFillsTheTableAndIsReadWithoutTheRuleTest()
    {
        var export = ProofExportSample.Base().Export;
        export.Str(0, "Nat", again: true);
        var bytes = export.ToBytes();

        var stated = ProofExportRuns.Check(bytes, new ProofExportExpectations { Bytes = bytes.Length });
        var understated = ProofExportRuns.Check(bytes, new ProofExportExpectations { Bytes = 16 });

        ProofExportRuns.Refused(stated, ProofExportCodes.ENTRY_DUPLICATE, export.Lines.Count);
        ProofExportRuns.Accepted(understated);
        Assert.That(understated.DuplicatesChecked, Is.False);
    }

    [Test]
    public void AnExportOfNoStatedSizeGetsTheBaseTableTest()
    {
        var export = ProofExportSample.Base().Export;
        var bytes = export.ToBytes();

        var verdict = ProofExportRuns.Check(bytes, new ProofExportExpectations());

        ProofExportRuns.Accepted(verdict);
        Assert.That(verdict.DuplicatesChecked, Is.True);
    }

    #endregion

    #region Tools

    private static IEnumerable<string> EntryNames()
    {
        return ENTRIES.Select(entry => entry.Name);
    }

    private static IEnumerable<string> NearNames()
    {
        return NEAR.Select(near => near.Name);
    }

    private static long Constant(ProofExportBuilder export, bool again, params long[] levels)
    {
        var name = export.Str(0, "c");
        return again ? export.ConstAgain(name, levels) : export.Const(name, levels);
    }

    /// <summary>An export of bound variables with a repeat of the first after so many entries.</summary>
    private static byte[] Repeats(int after)
    {
        var export = new ProofExportBuilder();
        for (var index = 0; index <= after; index++)
            export.Bvar((ulong)index);
        export.Bvar(0, again: true);
        return export.ToBytes();
    }

    #endregion
}
