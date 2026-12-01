namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// Reads the entries of an export: a name, a level or an expression, each as the one object
/// under its kind's key, with the format's keys in the exporter's order and no other. Every
/// index an entry uses is held to what is bound, and the entry is given to the repeated-entry
/// rule; the line's own index is bound by whoever reads the line (<see cref="ProofExportLine"/>).
/// </summary>
internal sealed class ProofExportTerms
{
    #region Constants

    private const int FIRST_TEXT_BYTES = 256;
    private const byte ZERO = (byte)'0';
    private const byte NINE = (byte)'9';

    #endregion

    #region Fields

    private readonly ProofExportBook m_book;
    private readonly ProofExportTheorems m_theorems;
    private readonly int m_maxLiteralDigits;

    private byte[] m_text = new byte[FIRST_TEXT_BYTES];

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the reader of an export's entries.
    /// </summary>
    /// <param name="book">What the export has bound.</param>
    /// <param name="theorems">The expected theorems.</param>
    /// <param name="maxLiteralDigits">The most digits of a number literal.</param>
    public ProofExportTerms(ProofExportBook book, ProofExportTheorems theorems, int maxLiteralDigits)
    {
        m_book = book;
        m_theorems = theorems;
        m_maxLiteralDigits = maxLiteralDigits;
    }

    #endregion

    #region Names And Levels

    /// <summary>A name with a text part: <c>{"pre":N,"str":"..."}</c>.</summary>
    /// <param name="cursor">The line, after the key <c>str</c>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool NameText(ref ProofExportCursor cursor)
    {
        if (!(cursor.Object() && cursor.Key("pre"u8) && Name(ref cursor, out var prefix)
              && cursor.Key("str"u8) && Text(ref cursor, out var text) && cursor.End()))
            return false;

        m_book.NameNode = m_theorems.Child(m_book.Node(prefix), text);
        m_book.Repeats = m_book.Entries.NameText(prefix, text);
        return true;
    }

    /// <summary>A name with a number part: <c>{"i":N,"pre":N}</c>.</summary>
    /// <param name="cursor">The line, after the key <c>num</c>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool NameNumber(ref ProofExportCursor cursor)
    {
        if (!(cursor.Object() && cursor.Key("i"u8) && cursor.Natural(out var number)
              && cursor.Key("pre"u8) && Name(ref cursor, out var prefix) && cursor.End()))
            return false;

        m_book.Repeats = m_book.Entries.NameNumber(prefix, number);
        return true;
    }

    /// <summary>The successor of a level: the level's index.</summary>
    /// <param name="cursor">The line, after the key <c>succ</c>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool LevelSucc(ref ProofExportCursor cursor)
    {
        if (!Level(ref cursor, out var level))
            return false;

        m_book.Repeats = m_book.Entries.Level(ProofExportKeys.LEVEL_SUCC, level);
        return true;
    }

    /// <summary>A maximum or an impredicative maximum of two levels: <c>[N,N]</c>.</summary>
    /// <param name="cursor">The line, after the key <c>max</c> or <c>imax</c>.</param>
    /// <param name="kind"><see cref="ProofExportKeys.LEVEL_MAX"/> or <see cref="ProofExportKeys.LEVEL_IMAX"/>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool LevelPair(ref ProofExportCursor cursor, byte kind)
    {
        if (!(cursor.Array() && Level(ref cursor, out var first) && Level(ref cursor, out var second) && cursor.EndArray()))
            return false;

        m_book.Repeats = m_book.Entries.Level(kind, first, second);
        return true;
    }

    /// <summary>A level parameter: its name's index.</summary>
    /// <param name="cursor">The line, after the key <c>param</c>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool LevelParam(ref ProofExportCursor cursor)
    {
        if (!Name(ref cursor, out var name))
            return false;

        m_book.Repeats = m_book.Entries.Level(ProofExportKeys.LEVEL_PARAM, name);
        return true;
    }

    #endregion

    #region Expressions

    /// <summary>A bound variable: its number.</summary>
    /// <param name="cursor">The line, after the key <c>bvar</c>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool Bvar(ref ProofExportCursor cursor)
    {
        if (!cursor.Natural(out var number))
            return false;

        m_book.Repeats = m_book.Entries.Bvar(number);
        return true;
    }

    /// <summary>A sort: its level's index.</summary>
    /// <param name="cursor">The line, after the key <c>sort</c>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool Sort(ref ProofExportCursor cursor)
    {
        if (!Level(ref cursor, out var level))
            return false;

        m_book.Repeats = m_book.Entries.Sort(level);
        return true;
    }

    /// <summary>A constant: <c>{"name":N,"us":[N,...]}</c>.</summary>
    /// <param name="cursor">The line, after the key <c>const</c>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool Const(ref ProofExportCursor cursor)
    {
        if (!(cursor.Object() && cursor.Key("name"u8) && Name(ref cursor, out var name) && cursor.Key("us"u8) && cursor.Array()))
            return false;

        var entries = m_book.Entries;
        entries.ConstStart(name);
        while (true)
        {
            if (!cursor.NaturalOrEnd(out var level, out var ended))
                return false;

            if (ended)
                break;

            if (!m_book.UseLevel(level))
                return false;

            entries.ConstLevel(level);
        }

        if (!cursor.End())
            return false;

        m_book.Repeats = entries.ConstEnd();
        return true;
    }

    /// <summary>An application: <c>{"arg":N,"fn":N}</c>.</summary>
    /// <param name="cursor">The line, after the key <c>app</c>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool App(ref ProofExportCursor cursor)
    {
        if (!(cursor.Object() && cursor.Key("arg"u8) && Expression(ref cursor, out var argument)
              && cursor.Key("fn"u8) && Expression(ref cursor, out var function) && cursor.End()))
            return false;

        m_book.Repeats = m_book.Entries.App(function, argument);
        return true;
    }

    /// <summary>A lambda or a dependent arrow: <c>{"binderInfo":"...","body":N,"name":N,"type":N}</c>.</summary>
    /// <param name="cursor">The line, after the key <c>lam</c> or <c>forallE</c>.</param>
    /// <param name="kind"><see cref="ProofExportKeys.LAM"/> or <see cref="ProofExportKeys.FORALL"/>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool Binder(ref ProofExportCursor cursor, byte kind)
    {
        if (!(cursor.Object() && cursor.Key("binderInfo"u8) && BinderMark(ref cursor, out var mark)
              && cursor.Key("body"u8) && Expression(ref cursor, out var body)
              && cursor.Key("name"u8) && Name(ref cursor, out var name)
              && cursor.Key("type"u8) && Expression(ref cursor, out var type) && cursor.End()))
            return false;

        m_book.Repeats = m_book.Entries.Binder(kind, mark, body, name, type);
        return true;
    }

    /// <summary>A <c>let</c>: <c>{"body":N,"name":N,"nondep":B,"type":N,"value":N}</c>.</summary>
    /// <param name="cursor">The line, after the key <c>letE</c>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool Let(ref ProofExportCursor cursor)
    {
        if (!(cursor.Object() && cursor.Key("body"u8) && Expression(ref cursor, out var body)
              && cursor.Key("name"u8) && Name(ref cursor, out var name)
              && cursor.Key("nondep"u8) && cursor.Flag(out var nondep)
              && cursor.Key("type"u8) && Expression(ref cursor, out var type)
              && cursor.Key("value"u8) && Expression(ref cursor, out var value) && cursor.End()))
            return false;

        m_book.Repeats = m_book.Entries.Let(nondep, body, name, type, value);
        return true;
    }

    /// <summary>A projection: <c>{"idx":N,"struct":N,"typeName":N}</c>.</summary>
    /// <param name="cursor">The line, after the key <c>proj</c>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool Proj(ref ProofExportCursor cursor)
    {
        if (!(cursor.Object() && cursor.Key("idx"u8) && cursor.Natural(out var number)
              && cursor.Key("struct"u8) && Expression(ref cursor, out var structure)
              && cursor.Key("typeName"u8) && Name(ref cursor, out var typeName) && cursor.End()))
            return false;

        m_book.Repeats = m_book.Entries.Proj(number, structure, typeName);
        return true;
    }

    /// <summary>
    /// A number literal: a string of decimal digits without a leading zero, no longer than a
    /// literal may be.
    /// </summary>
    /// <param name="cursor">The line, after the key <c>natVal</c>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool NatVal(ref ProofExportCursor cursor)
    {
        if (!cursor.Word())
            return false;

        var digits = cursor.Value;
        if (digits.Length > m_maxLiteralDigits)
            return m_book.Refuse(ProofExportCodes.LITERAL_TOO_LONG, $"a number literal of {digits.Length} digits (the limit is {m_maxLiteralDigits})");

        if (digits.IsEmpty || digits.IndexOfAnyExceptInRange(ZERO, NINE) >= 0)
            return cursor.Refuse("a number literal that is not a string of decimal digits");

        if (digits.Length > 1 && digits[0] == ZERO)
            return cursor.Refuse("a number literal with a leading zero");

        m_book.NoteLiteral(digits.Length);
        m_book.Repeats = m_book.Entries.Literal(ProofExportKeys.NAT_TEXT, digits);
        return true;
    }

    /// <summary>A string literal.</summary>
    /// <param name="cursor">The line, after the key <c>strVal</c>.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool StrVal(ref ProofExportCursor cursor)
    {
        if (!Text(ref cursor, out var text))
            return false;

        m_book.Repeats = m_book.Entries.Literal(ProofExportKeys.STR_TEXT, text);
        return true;
    }

    /// <summary>A metadata node: <c>{"data":{...},"expr":N}</c>. The data is an object taken as the line writes it.</summary>
    /// <param name="cursor">The line, after the key <c>mdata</c>.</param>
    /// <param name="line">The line's bytes.</param>
    /// <returns>False when the entry breaks a rule.</returns>
    public bool Mdata(ref ProofExportCursor cursor, ReadOnlySpan<byte> line)
    {
        if (!(cursor.Object() && cursor.Key("data"u8) && cursor.AnyObject(out var start, out var length)
              && cursor.Key("expr"u8) && Expression(ref cursor, out var expression) && cursor.End()))
            return false;

        m_book.Repeats = m_book.Entries.Mdata(line.Slice(start, length), expression);
        return true;
    }

    #endregion

    #region Tools

    private bool Name(ref ProofExportCursor cursor, out ulong index)
    {
        return cursor.Natural(out index) && m_book.UseName(index);
    }

    private bool Level(ref ProofExportCursor cursor, out ulong index)
    {
        return cursor.Natural(out index) && m_book.UseLevel(index);
    }

    private bool Expression(ref ProofExportCursor cursor, out ulong index)
    {
        return cursor.Natural(out index) && m_book.UseExpression(index);
    }

    private static bool BinderMark(ref ProofExportCursor cursor, out int mark)
    {
        mark = 0;
        if (!cursor.Word())
            return false;

        var word = cursor.Value;
        if (word.SequenceEqual("default"u8))
            mark = 0;
        else if (word.SequenceEqual("implicit"u8))
            mark = 1;
        else if (word.SequenceEqual("instImplicit"u8))
            mark = 2;
        else if (word.SequenceEqual("strictImplicit"u8))
            mark = 3;
        else
            return cursor.Refuse($"'{ProofExportText.Token(word)}' is no binder mark of the format");

        return true;
    }

    /// <summary>Reads a string and gives its text: the bytes of the line when it is written plainly, the bytes read of their escapes otherwise.</summary>
    private bool Text(ref ProofExportCursor cursor, out ReadOnlySpan<byte> text)
    {
        text = default;
        if (!cursor.String())
            return false;

        var raw = cursor.Value;
        if (!cursor.IsEscaped)
        {
            text = raw;
            return true;
        }

        if (m_text.Length < raw.Length)
            m_text = new byte[Math.Max(raw.Length, m_text.Length * 2)];

        if (!ProofExportText.TryUnescape(raw, m_text, out var written))
            return cursor.Refuse("a string with half of a surrogate pair, which is no character");

        text = m_text.AsSpan(0, written);
        return true;
    }

    #endregion
}
