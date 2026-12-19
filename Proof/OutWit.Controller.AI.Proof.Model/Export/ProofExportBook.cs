namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// What an export has bound so far, and the rules of binding and of use: every name, level and
/// expression gets the next index of its kind, once, and is used only after it is bound; no
/// constant is declared twice; no term is deeper than allowed. For every name it keeps where
/// the name stands among the expected theorems and whether a constant was declared under it
/// (two bytes a name), for every expression its depth (two bytes an expression); and the names
/// and the uses the axioms used are found by (<see cref="ProofExportAxioms"/>).
/// </summary>
internal sealed class ProofExportBook
{
    #region Constants

    private const string NAME = "name";
    private const string LEVEL = "level";
    private const string EXPRESSION = "expression";

    // A name's state is 16 bits: the place of the name in the tree of the expected theorems in
    // the low 15, and above them one bit that says a constant was declared under the name. The
    // tree never numbers a place above ProofExportTheorems.LAST, which is what the 15 bits hold.
    private const ushort NODE_MASK = ProofExportTheorems.LAST;
    private const ushort DECLARED = NODE_MASK + 1;

    #endregion

    #region Fields

    private readonly ProofExportRefusal m_refusal;
    private readonly ProofExportTheorems m_theorems;
    private readonly int m_maxTermDepth;

    private readonly ProofExportShorts m_nameStates = new();
    private readonly ProofExportShorts m_depths = new();

    private int m_childDepth;

    #endregion

    #region Constructors

    /// <summary>
    /// Opens the book of an export: the anonymous name and the level zero are bound, nothing else.
    /// </summary>
    /// <param name="refusal">Where a broken rule is reported.</param>
    /// <param name="theorems">The expected theorems.</param>
    /// <param name="entries">The repeated-entry rule.</param>
    /// <param name="maxTermDepth">The deepest term allowed.</param>
    public ProofExportBook(ProofExportRefusal refusal, ProofExportTheorems theorems, ProofExportEntries entries, int maxTermDepth)
    {
        m_refusal = refusal;
        m_theorems = theorems;
        m_maxTermDepth = maxTermDepth;
        Entries = entries;
        m_nameStates.Add(ProofExportTheorems.ROOT);
    }

    #endregion

    #region Lines

    /// <summary>Forgets what the line before left: the depth under the line's expression, whether its entry is a repeat, where its name stands.</summary>
    public void BeginLine()
    {
        m_childDepth = 0;
        Repeats = false;
        NameNode = ProofExportTheorems.NONE;
    }

    /// <summary>
    /// Reports a broken rule.
    /// </summary>
    /// <param name="code">The rule's code.</param>
    /// <param name="reason">What is wrong.</param>
    /// <returns>Always false.</returns>
    public bool Refuse(string code, string reason)
    {
        return m_refusal.Set(code, reason);
    }

    #endregion

    #region Uses

    /// <summary>Holds a use of a name to the names bound.</summary>
    /// <param name="index">The index used.</param>
    /// <returns>False when the name is not bound yet.</returns>
    public bool UseName(ulong index)
    {
        return index < (ulong)Names || Unbound(NAME, index, Names);
    }

    /// <summary>Holds a use of a level to the levels bound.</summary>
    /// <param name="index">The index used.</param>
    /// <returns>False when the level is not bound yet.</returns>
    public bool UseLevel(ulong index)
    {
        return index < (ulong)Levels || Unbound(LEVEL, index, Levels);
    }

    /// <summary>Holds a use of an expression to the expressions bound, and notes how deep it is.</summary>
    /// <param name="index">The index used.</param>
    /// <returns>False when the expression is not bound yet.</returns>
    public bool UseExpression(ulong index)
    {
        if (index >= (ulong)Expressions)
            return Unbound(EXPRESSION, index, Expressions);

        m_childDepth = Math.Max(m_childDepth, m_depths[(long)index]);
        return true;
    }

    /// <summary>Where a bound name stands among the expected theorems.</summary>
    /// <param name="index">The name's index.</param>
    /// <returns>Its place in the tree, or <see cref="ProofExportTheorems.NONE"/>.</returns>
    public ushort Node(ulong index)
    {
        return (ushort)(m_nameStates[(long)index] & NODE_MASK);
    }

    #endregion

    #region Declarations

    /// <summary>
    /// Counts a constant declared under a bound name.
    /// </summary>
    /// <param name="name">The name's index.</param>
    /// <returns>False when a constant was declared under the name already.</returns>
    public bool Declare(ulong name)
    {
        var state = m_nameStates[(long)name];
        if ((state & DECLARED) != 0)
            return Refuse(ProofExportCodes.ENTRY_DUPLICATE, $"the constant of name {name} is declared twice");

        m_nameStates.Set((long)name, (ushort)(state | DECLARED));
        Constants++;
        return true;
    }

    /// <summary>Notes an axiom declared under a bound name.</summary>
    /// <param name="name">The index of the axiom's name.</param>
    public void DeclareAxiom(ulong name)
    {
        Axioms.Declare(name);
    }

    /// <summary>Notes a constant expression's reference to a bound name.</summary>
    /// <param name="name">The index of the name the expression refers to.</param>
    public void Refer(ulong name)
    {
        Axioms.Refer(name);
    }

    /// <summary>Counts a theorem among the constants, and notes it when it is an expected one.</summary>
    /// <param name="name">The index of the theorem's name.</param>
    public void DeclareTheorem(ulong name)
    {
        Theorems++;
        m_theorems.Declared(Node(name));
    }

    /// <summary>Notes the digits of a number literal.</summary>
    /// <param name="digits">How many digits it has.</param>
    public void NoteLiteral(int digits)
    {
        LargestLiteralDigits = Math.Max(LargestLiteralDigits, digits);
    }

    #endregion

    #region Bindings

    /// <summary>Binds the line's name.</summary>
    /// <param name="index">The index the line gives it.</param>
    /// <returns>False when the index is not the next, or the name repeats an earlier one.</returns>
    public bool BindName(ulong index)
    {
        if (index != (ulong)Names)
            return OutOfOrder(NAME, index, Names);

        m_nameStates.Add(NameNode);
        Axioms.Bind();
        Names++;
        return Bound(NAME, index);
    }

    /// <summary>Binds the line's level.</summary>
    /// <param name="index">The index the line gives it.</param>
    /// <returns>False when the index is not the next, or the level repeats an earlier one.</returns>
    public bool BindLevel(ulong index)
    {
        if (index != (ulong)Levels)
            return OutOfOrder(LEVEL, index, Levels);

        Levels++;
        return Bound(LEVEL, index);
    }

    /// <summary>Binds the line's expression: one deeper than the deepest expression it uses.</summary>
    /// <param name="index">The index the line gives it.</param>
    /// <returns>False when the index is not the next, the term is too deep, or the expression repeats an earlier one.</returns>
    public bool BindExpression(ulong index)
    {
        if (index != (ulong)Expressions)
            return OutOfOrder(EXPRESSION, index, Expressions);

        var depth = m_childDepth + 1;
        if (depth > m_maxTermDepth)
            return Refuse(ProofExportCodes.TERM_TOO_DEEP, $"expression {index} is {depth} deep (the limit is {m_maxTermDepth})");

        m_depths.Add((ushort)depth);
        Expressions++;
        DeepestTerm = Math.Max(DeepestTerm, depth);
        return Bound(EXPRESSION, index);
    }

    private bool Bound(string kind, ulong index)
    {
        if (Repeats)
            return Refuse(ProofExportCodes.ENTRY_DUPLICATE, $"the {kind} bound as {index} repeats an earlier entry");

        Entries.Count();
        return true;
    }

    private bool OutOfOrder(string kind, ulong index, long next)
    {
        return Refuse(ProofExportCodes.INDEX_INVALID, $"{kind} index {index} where {next} is next (an index is bound once, in order)");
    }

    private bool Unbound(string kind, ulong index, long next)
    {
        return Refuse(ProofExportCodes.INDEX_INVALID, $"{kind} {index} is used before it is bound (the next to bind is {next})");
    }

    #endregion

    #region Properties

    /// <summary>The repeated-entry rule.</summary>
    public ProofExportEntries Entries { get; }

    /// <summary>The names, and the axioms declared and referred to.</summary>
    public ProofExportAxioms Axioms { get; } = new();

    /// <summary>The names bound, the anonymous name counted: the next name's index.</summary>
    public long Names { get; private set; } = 1;

    /// <summary>The levels bound, the level zero counted: the next level's index.</summary>
    public long Levels { get; private set; } = 1;

    /// <summary>The expressions bound: the next expression's index.</summary>
    public long Expressions { get; private set; }

    /// <summary>The constants declared.</summary>
    public long Constants { get; private set; }

    /// <summary>The theorems among them.</summary>
    public long Theorems { get; private set; }

    /// <summary>The digits of the largest number literal.</summary>
    public int LargestLiteralDigits { get; private set; }

    /// <summary>The deepest term bound.</summary>
    public int DeepestTerm { get; private set; }

    /// <summary>Whether the entry of the line being read repeats an earlier one: set by whoever reads the entry, held when the line is bound.</summary>
    public bool Repeats { get; set; }

    /// <summary>Where the name of the line being read stands among the expected theorems: set by whoever reads the name, kept when the line is bound.</summary>
    public ushort NameNode { get; set; }

    #endregion
}
