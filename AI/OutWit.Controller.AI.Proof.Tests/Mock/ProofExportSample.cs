namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Small exports that are well formed, written by the builder: the base every broken shape is
/// made from (the natural numbers, an equality, three theorems, one of each kind of declaration),
/// and others that hold what the base does not (metadata, escapes, names that are no ASCII, a
/// number that does not fit 32 bits). None is checked by a kernel, and none needs to be: the
/// pre-check reads how an export is written, not what it proves.
/// </summary>
internal sealed class ProofExportSample
{
    #region Constants

    /// <summary>The theorems the base declares.</summary>
    public static readonly IReadOnlyList<string> THEOREMS = ["sum_true", "sum_other", "sum_slow"];

    #endregion

    #region Constructors

    private ProofExportSample(ProofExportBuilder export)
    {
        Export = export;
    }

    #endregion

    #region Functions

    /// <summary>The base: a small export with three theorems.</summary>
    /// <returns>The export and the places of what a test breaks.</returns>
    public static ProofExportSample Base()
    {
        var b = new ProofExportBuilder();
        var sample = new ProofExportSample(b);

        var nat = b.Name("Nat");
        var zero = b.Name("Nat.zero");
        var succ = b.Name("Nat.succ");
        var rec = b.Name("Nat.rec");
        var add = b.Name("Nat.add");
        var text = b.Name("String");
        sample.EqName = b.Name("Eq");
        sample.ReflName = b.Name("Eq.refl");
        var u = b.Name("u");
        var n = b.Name("n");
        var hygienic = b.Num(b.Str(b.Str(n, "_@"), "_hyg"), 0);

        var parameter = b.Param(u);
        sample.One = b.Succ(0);
        var max = b.Max(parameter, sample.One);
        var imax = b.Imax(parameter, sample.One);

        var sortOne = b.Sort(sample.One);
        sample.Nat = b.Const(nat);
        sample.Zero = b.Const(zero);
        sample.Succ = b.Const(succ);
        sample.Add = b.Const(add);
        sample.String = b.Const(text);
        var eq = b.Const(sample.EqName, sample.One);
        var refl = b.Const(sample.ReflName, sample.One);
        var first = b.Bvar(0);
        var second = b.Bvar(1);
        var natToNat = b.Forall(n, sample.Nat, sample.Nat);
        var natToNatToNat = b.Forall(n, sample.Nat, natToNat);

        b.Inductive(nat, sortOne, [(zero, sample.Nat), (succ, natToNat)], rec, b.Forall(hygienic, sample.Nat, b.Sort(max)), [sample.Zero, sample.Succ]);
        var quot = b.Name("Quot");
        b.Quot("type", quot, sortOne, u);
        b.Quot("ctor", b.Name("Quot.mk"), sortOne, u);
        b.Quot("lift", b.Name("Quot.lift"), sortOne, u);
        b.Quot("ind", b.Name("Quot.ind"), sortOne, u);
        b.Axiom(b.Name("propext"), b.Sort(imax));
        b.Definition(add, natToNatToNat, b.Lam(n, sample.Nat, b.Lam(hygienic, sample.Nat, first, "implicit")), "\"abbrev\"");

        var two = b.NatVal("2");
        var four = b.NatVal("4");
        var eqNat = b.App(eq, sample.Nat);
        var reflNat = b.App(refl, sample.Nat);
        var sum = b.App(b.App(sample.Add, two), two);
        var trueProof = b.App(reflNat, four);
        sample.TrueLine = b.Theorem(b.Name("sum_true"), b.App(b.App(eqNat, sum), four), trueProof);

        var three = b.NatVal("3");
        var six = b.NatVal("6");
        var otherSum = b.App(b.App(sample.Add, three), three);
        sample.OtherLine = b.Theorem(b.Name("sum_other"), b.App(b.App(eqNat, otherSum), six), b.App(reflNat, six));

        var recursive = b.Name("sumRec");
        b.Definition(recursive, natToNat, b.Lam(n, sample.Nat, b.Let(hygienic, sample.Nat, first, b.Proj(nat, 0, second))));
        sample.Literal = b.NatVal("377");
        sample.LiteralLine = b.Lines.Count - 1;
        var none = b.NatVal("0");
        var slow = b.App(b.App(eqNat, b.App(b.Const(recursive), sample.Literal)), none);
        sample.SlowLine = b.Theorem(b.Name("sum_slow"), slow, b.App(reflNat, none));

        b.Definition(b.Name("sumStr"), sample.String, b.StrVal("sum"), "\"opaque\"");
        b.Opaque(b.Name("sumOpaque"), sample.Nat, sample.Zero);
        return sample;
    }

    /// <summary>
    /// An export of what the base lacks: a metadata node, strings with escapes and with
    /// characters that are no ASCII, a name with a number that does not fit 32 bits, a constant
    /// with several levels, every binder mark, a <c>let</c> marked as not dependent.
    /// </summary>
    /// <returns>The export.</returns>
    public static ProofExportBuilder Other()
    {
        var b = new ProofExportBuilder();
        var alpha = b.Name("\u03b1");
        var quoted = b.Str(alpha, "a \"quoted\" part\twith a tab");
        var numbered = b.Num(quoted, 18_446_744_073_709_551_615UL);
        var small = b.Num(numbered, 7);
        var u = b.Name("u");
        var v = b.Name("v");
        var levelU = b.Param(u);
        var levelV = b.Param(v);
        var both = b.Max(levelU, b.Succ(levelV));
        var type = b.Sort(both);
        var constant = b.Const(small, levelU, levelV, both);
        var single = b.Const(alpha, levelU);
        var bound = b.Bvar(0);
        var far = b.Bvar(5_000_000_000UL);
        var implicitArrow = b.Forall(alpha, type, bound, "implicit");
        var strictArrow = b.Forall(alpha, type, bound, "strictImplicit");
        var instance = b.Lam(u, implicitArrow, b.App(constant, far), "instImplicit");
        var let = b.Let(v, type, single, b.App(instance, strictArrow), nondep: true);
        var tagged = b.Mdata("{\"note\":[1,{\"deep\":\"x\"}]}", let);
        var literal = b.StrVal("line one\nline two \u2200 x, \ud83d\ude00");
        var projection = b.Proj(alpha, 3, tagged);
        b.Definition(alpha, type, b.App(projection, literal), "{\"regular\":4294967295}", "partial");
        b.Theorem(b.Name("\u03b1.theorem"), type, b.NatVal("123456789012345678901234567890"));
        return b;
    }

    /// <summary>The smallest export with something in it: a name, a sort and an axiom.</summary>
    /// <returns>The export.</returns>
    public static ProofExportBuilder Tiny()
    {
        var b = new ProofExportBuilder();
        b.Axiom(b.Name("A"), b.Sort(0));
        return b;
    }

    #endregion

    #region Properties

    /// <summary>The export.</summary>
    public ProofExportBuilder Export { get; }

    /// <summary>The expression of the constant <c>Nat</c>.</summary>
    public long Nat { get; private set; }

    /// <summary>The expression of the constant <c>Nat.zero</c>.</summary>
    public long Zero { get; private set; }

    /// <summary>The expression of the constant <c>Nat.succ</c>.</summary>
    public long Succ { get; private set; }

    /// <summary>The expression of the constant <c>Nat.add</c>.</summary>
    public long Add { get; private set; }

    /// <summary>The expression of the constant <c>String</c>.</summary>
    public long String { get; private set; }

    /// <summary>The name <c>Eq</c>.</summary>
    public long EqName { get; private set; }

    /// <summary>The name <c>Eq.refl</c>.</summary>
    public long ReflName { get; private set; }

    /// <summary>The level one.</summary>
    public long One { get; private set; }

    /// <summary>The expression of the literal 377.</summary>
    public long Literal { get; private set; }

    /// <summary>The place of the literal's line.</summary>
    public int LiteralLine { get; private set; }

    /// <summary>The place of the line of the theorem <c>sum_true</c>.</summary>
    public int TrueLine { get; private set; }

    /// <summary>The place of the line of the theorem <c>sum_other</c>.</summary>
    public int OtherLine { get; private set; }

    /// <summary>The place of the line of the theorem <c>sum_slow</c>.</summary>
    public int SlowLine { get; private set; }

    #endregion
}
