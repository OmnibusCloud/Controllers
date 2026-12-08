namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// Reads the declarations of an export: an axiom, a definition, a theorem, an opaque constant, a
/// constant of the quotient, or an inductive block with its types, constructors and recursors;
/// each as the one object under its kind's key, with the format's keys in the exporter's order
/// and no other. Every index a declaration uses is held to what is bound, and every constant
/// it declares is counted under its name, once.
/// <para>
/// Whether a declaration is right is a kernel's business; here it only has to be written as the
/// exporter writes one.
/// </para>
/// </summary>
internal sealed class ProofExportDeclarations
{
    #region Fields

    private readonly ProofExportBook m_book;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the reader of an export's declarations.
    /// </summary>
    /// <param name="book">What the export has bound.</param>
    public ProofExportDeclarations(ProofExportBook book)
    {
        m_book = book;
    }

    #endregion

    #region Constants Of One Line

    /// <summary>An axiom: <c>{"isUnsafe":B,"levelParams":[N,...],"name":N,"type":N}</c>.</summary>
    /// <param name="cursor">The line, after the key <c>axiom</c>.</param>
    /// <returns>False when the declaration breaks a rule.</returns>
    public bool Axiom(ref ProofExportCursor cursor)
    {
        if (!(cursor.Object() && cursor.Key("isUnsafe"u8) && cursor.Flag(out _)
              && cursor.Key("levelParams"u8) && Names(ref cursor)
              && cursor.Key("name"u8) && Declared(ref cursor, out var name)
              && cursor.Key("type"u8) && Expression(ref cursor) && cursor.End()))
            return false;

        m_book.DeclareAxiom(name);
        return true;
    }

    /// <summary>A definition: <c>{"all":[...],"hints":...,"levelParams":[...],"name":N,"safety":"...","type":N,"value":N}</c>.</summary>
    /// <param name="cursor">The line, after the key <c>def</c>.</param>
    /// <returns>False when the declaration breaks a rule.</returns>
    public bool Definition(ref ProofExportCursor cursor)
    {
        return cursor.Object() && cursor.Key("all"u8) && Names(ref cursor)
               && cursor.Key("hints"u8) && Hints(ref cursor)
               && cursor.Key("levelParams"u8) && Names(ref cursor)
               && cursor.Key("name"u8) && Declared(ref cursor, out _)
               && cursor.Key("safety"u8) && Word(ref cursor, "partial"u8, "safe"u8, "unsafe"u8, default)
               && cursor.Key("type"u8) && Expression(ref cursor)
               && cursor.Key("value"u8) && Expression(ref cursor) && cursor.End();
    }

    /// <summary>A theorem: <c>{"all":[...],"levelParams":[...],"name":N,"type":N,"value":N}</c>.</summary>
    /// <param name="cursor">The line, after the key <c>thm</c>.</param>
    /// <returns>False when the declaration breaks a rule.</returns>
    public bool Theorem(ref ProofExportCursor cursor)
    {
        if (!(cursor.Object() && cursor.Key("all"u8) && Names(ref cursor)
              && cursor.Key("levelParams"u8) && Names(ref cursor)
              && cursor.Key("name"u8) && Declared(ref cursor, out var name)
              && cursor.Key("type"u8) && Expression(ref cursor)
              && cursor.Key("value"u8) && Expression(ref cursor) && cursor.End()))
            return false;

        m_book.DeclareTheorem(name);
        return true;
    }

    /// <summary>An opaque constant: <c>{"all":[...],"isUnsafe":B,"levelParams":[...],"name":N,"type":N,"value":N}</c>.</summary>
    /// <param name="cursor">The line, after the key <c>opaque</c>.</param>
    /// <returns>False when the declaration breaks a rule.</returns>
    public bool Opaque(ref ProofExportCursor cursor)
    {
        return cursor.Object() && cursor.Key("all"u8) && Names(ref cursor)
               && cursor.Key("isUnsafe"u8) && cursor.Flag(out _)
               && cursor.Key("levelParams"u8) && Names(ref cursor)
               && cursor.Key("name"u8) && Declared(ref cursor, out _)
               && cursor.Key("type"u8) && Expression(ref cursor)
               && cursor.Key("value"u8) && Expression(ref cursor) && cursor.End();
    }

    /// <summary>A constant of the quotient: <c>{"kind":"...","levelParams":[...],"name":N,"type":N}</c>.</summary>
    /// <param name="cursor">The line, after the key <c>quot</c>.</param>
    /// <returns>False when the declaration breaks a rule.</returns>
    public bool Quotient(ref ProofExportCursor cursor)
    {
        return cursor.Object() && cursor.Key("kind"u8) && Word(ref cursor, "ctor"u8, "ind"u8, "lift"u8, "type"u8)
               && cursor.Key("levelParams"u8) && Names(ref cursor)
               && cursor.Key("name"u8) && Declared(ref cursor, out _)
               && cursor.Key("type"u8) && Expression(ref cursor) && cursor.End();
    }

    #endregion

    #region Inductive Blocks

    /// <summary>An inductive block: <c>{"ctors":[...],"recs":[...],"types":[...]}</c>, with a type at least.</summary>
    /// <param name="cursor">The line, after the key <c>inductive</c>.</param>
    /// <returns>False when the declaration breaks a rule.</returns>
    public bool Inductive(ref ProofExportCursor cursor)
    {
        if (!(cursor.Object() && cursor.Key("ctors"u8) && cursor.Array()))
            return false;

        while (true)
        {
            if (!cursor.ObjectOrEnd(out var ended))
                return false;

            if (ended)
                break;

            if (!Constructor(ref cursor))
                return false;
        }

        if (!(cursor.Key("recs"u8) && cursor.Array()))
            return false;

        while (true)
        {
            if (!cursor.ObjectOrEnd(out var ended))
                return false;

            if (ended)
                break;

            if (!Recursor(ref cursor))
                return false;
        }

        if (!(cursor.Key("types"u8) && cursor.Array()))
            return false;

        var types = 0;
        while (true)
        {
            if (!cursor.ObjectOrEnd(out var ended))
                return false;

            if (ended)
                break;

            if (!Type(ref cursor))
                return false;

            types++;
        }

        if (types == 0)
            return cursor.Refuse("an inductive block without a type");

        return cursor.End();
    }

    private bool Constructor(ref ProofExportCursor cursor)
    {
        return cursor.Key("cidx"u8) && cursor.Natural(out _)
               && cursor.Key("induct"u8) && Name(ref cursor)
               && cursor.Key("isUnsafe"u8) && cursor.Flag(out _)
               && cursor.Key("levelParams"u8) && Names(ref cursor)
               && cursor.Key("name"u8) && Declared(ref cursor, out _)
               && cursor.Key("numFields"u8) && cursor.Natural(out _)
               && cursor.Key("numParams"u8) && cursor.Natural(out _)
               && cursor.Key("type"u8) && Expression(ref cursor) && cursor.End();
    }

    private bool Recursor(ref ProofExportCursor cursor)
    {
        if (!(cursor.Key("all"u8) && Names(ref cursor)
              && cursor.Key("isUnsafe"u8) && cursor.Flag(out _)
              && cursor.Key("k"u8) && cursor.Flag(out _)
              && cursor.Key("levelParams"u8) && Names(ref cursor)
              && cursor.Key("name"u8) && Declared(ref cursor, out _)
              && cursor.Key("numIndices"u8) && cursor.Natural(out _)
              && cursor.Key("numMinors"u8) && cursor.Natural(out _)
              && cursor.Key("numMotives"u8) && cursor.Natural(out _)
              && cursor.Key("numParams"u8) && cursor.Natural(out _)
              && cursor.Key("rules"u8) && cursor.Array()))
            return false;

        while (true)
        {
            if (!cursor.ObjectOrEnd(out var ended))
                return false;

            if (ended)
                break;

            if (!(cursor.Key("ctor"u8) && Name(ref cursor)
                  && cursor.Key("nfields"u8) && cursor.Natural(out _)
                  && cursor.Key("rhs"u8) && Expression(ref cursor) && cursor.End()))
                return false;
        }

        return cursor.Key("type"u8) && Expression(ref cursor) && cursor.End();
    }

    private bool Type(ref ProofExportCursor cursor)
    {
        return cursor.Key("all"u8) && Names(ref cursor)
               && cursor.Key("ctors"u8) && Names(ref cursor)
               && cursor.Key("isRec"u8) && cursor.Flag(out _)
               && cursor.Key("isReflexive"u8) && cursor.Flag(out _)
               && cursor.Key("isUnsafe"u8) && cursor.Flag(out _)
               && cursor.Key("levelParams"u8) && Names(ref cursor)
               && cursor.Key("name"u8) && Declared(ref cursor, out _)
               && cursor.Key("numIndices"u8) && cursor.Natural(out _)
               && cursor.Key("numNested"u8) && cursor.Natural(out _)
               && cursor.Key("numParams"u8) && cursor.Natural(out _)
               && cursor.Key("type"u8) && Expression(ref cursor) && cursor.End();
    }

    #endregion

    #region Tools

    private bool Name(ref ProofExportCursor cursor)
    {
        return cursor.Natural(out var index) && m_book.UseName(index);
    }

    private bool Expression(ref ProofExportCursor cursor)
    {
        return cursor.Natural(out var index) && m_book.UseExpression(index);
    }

    /// <summary>Reads the name a constant is declared under, and counts the constant.</summary>
    private bool Declared(ref ProofExportCursor cursor, out ulong name)
    {
        return cursor.Natural(out name) && m_book.UseName(name) && m_book.Declare(name);
    }

    private bool Names(ref ProofExportCursor cursor)
    {
        if (!cursor.Array())
            return false;

        while (true)
        {
            if (!cursor.NaturalOrEnd(out var index, out var ended))
                return false;

            if (ended)
                return true;

            if (!m_book.UseName(index))
                return false;
        }
    }

    /// <summary>The reducibility hints of a definition: <c>"opaque"</c>, <c>"abbrev"</c>, or <c>{"regular":N}</c>.</summary>
    private static bool Hints(ref ProofExportCursor cursor)
    {
        if (!cursor.WordOrObject(out var isObject))
            return false;

        if (isObject)
            return cursor.Key("regular"u8) && cursor.Natural(out _) && cursor.End();

        var word = cursor.Value;
        return word.SequenceEqual("opaque"u8) || word.SequenceEqual("abbrev"u8) || Unknown(ref cursor, word);
    }

    private static bool Word(ref ProofExportCursor cursor, ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, ReadOnlySpan<byte> third, ReadOnlySpan<byte> fourth)
    {
        if (!cursor.Word())
            return false;

        var word = cursor.Value;
        return word.SequenceEqual(first) || word.SequenceEqual(second) || word.SequenceEqual(third)
               || !fourth.IsEmpty && word.SequenceEqual(fourth) || Unknown(ref cursor, word);
    }

    private static bool Unknown(ref ProofExportCursor cursor, ReadOnlySpan<byte> word)
    {
        return cursor.Refuse($"'{ProofExportText.Token(word)}' is no word of the format here");
    }

    #endregion
}
