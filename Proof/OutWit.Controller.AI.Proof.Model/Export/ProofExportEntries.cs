namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// The repeated-entry rule: a canonical export holds each name, level and expression once.
/// Every entry is written into the table as its keys (<see cref="ProofExportKeys"/>), and an
/// entry whose last key is in the table already repeats an earlier one, exactly.
/// <para>
/// The table is made when the first entry asks for it, with the slots decided before: an export
/// that is refused before it has an entry (at its meta line, say) costs no table.
/// </para>
/// <para>
/// The rule is left out, for the rest of the export, when the export has more entries than the
/// rule covers or when the table gives up (<see cref="ProofExportTable"/>); the table is let go
/// then, and <see cref="Checked"/> says so.
/// </para>
/// </summary>
internal sealed class ProofExportEntries
{
    #region Fields

    private readonly long m_maxEntries;
    private readonly Func<ulong, ulong>? m_hash;

    private ProofExportTable? m_table;
    private bool m_leftOut;
    private string? m_skippedReason;

    private long m_count;
    private long m_keys;
    private long m_probes;

    private bool m_constAlive;
    private bool m_constFirst;
    private bool m_constPending;
    private ulong m_constLink;
    private ulong m_constLevel;

    #endregion

    #region Constructors

    /// <summary>
    /// Starts the rule. Nothing is allocated yet.
    /// </summary>
    /// <param name="slots">The slots the table will have (<see cref="ProofExportTable.SlotsFor"/>).</param>
    /// <param name="maxEntries">The most entries the rule covers.</param>
    /// <param name="hash">A hash in place of the table's own, for a test; null otherwise.</param>
    public ProofExportEntries(long slots, long maxEntries, Func<ulong, ulong>? hash = null)
    {
        m_maxEntries = maxEntries;
        m_hash = hash;
        Slots = slots;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Counts an entry the export has bound; past the most the rule covers, the rule is left out.
    /// </summary>
    public void Count()
    {
        m_count++;
        if (m_count > m_maxEntries)
            GiveUp(ProofRunWords.ENTRIES_OVER_LIMIT);
    }

    #endregion

    #region Names And Levels

    /// <summary>A name with a text part.</summary>
    /// <param name="prefix">The name it extends.</param>
    /// <param name="text">The part's text, read of its escapes.</param>
    /// <returns>True when the entry repeats an earlier one.</returns>
    public bool NameText(ulong prefix, ReadOnlySpan<byte> text)
    {
        return Text(ProofExportKeys.NAME_TEXT, prefix, text, out var repeated) && repeated;
    }

    /// <summary>A name with a number part.</summary>
    /// <param name="prefix">The name it extends.</param>
    /// <param name="number">The part's number.</param>
    /// <returns>True when the entry repeats an earlier one.</returns>
    public bool NameNumber(ulong prefix, ulong number)
    {
        return Scalar(number, out var symbol) && Whole(ProofExportKeys.Key(ProofExportKeys.NAME_NUMBER, prefix, symbol));
    }

    /// <summary>A level made of one other: a successor (of a level) or a parameter (by its name).</summary>
    /// <param name="kind"><see cref="ProofExportKeys.LEVEL_SUCC"/> or <see cref="ProofExportKeys.LEVEL_PARAM"/>.</param>
    /// <param name="of">The level, or the name.</param>
    /// <returns>True when the entry repeats an earlier one.</returns>
    public bool Level(byte kind, ulong of)
    {
        return Whole(ProofExportKeys.Key(kind, 0, of));
    }

    /// <summary>A level made of two: a maximum or an impredicative maximum.</summary>
    /// <param name="kind"><see cref="ProofExportKeys.LEVEL_MAX"/> or <see cref="ProofExportKeys.LEVEL_IMAX"/>.</param>
    /// <param name="first">The first level.</param>
    /// <param name="second">The second level.</param>
    /// <returns>True when the entry repeats an earlier one.</returns>
    public bool Level(byte kind, ulong first, ulong second)
    {
        return Whole(ProofExportKeys.Key(kind, first, second));
    }

    #endregion

    #region Expressions

    /// <summary>A bound variable.</summary>
    /// <param name="number">Its number.</param>
    /// <returns>True when the entry repeats an earlier one.</returns>
    public bool Bvar(ulong number)
    {
        return Scalar(number, out var symbol) && Whole(ProofExportKeys.Key(ProofExportKeys.BVAR, 0, symbol));
    }

    /// <summary>A sort.</summary>
    /// <param name="level">Its level.</param>
    /// <returns>True when the entry repeats an earlier one.</returns>
    public bool Sort(ulong level)
    {
        return Whole(ProofExportKeys.Key(ProofExportKeys.SORT, 0, level));
    }

    /// <summary>An application.</summary>
    /// <param name="function">The function.</param>
    /// <param name="argument">The argument.</param>
    /// <returns>True when the entry repeats an earlier one.</returns>
    public bool App(ulong function, ulong argument)
    {
        return Whole(ProofExportKeys.Key(ProofExportKeys.APP, function, argument));
    }

    /// <summary>A lambda or a dependent arrow.</summary>
    /// <param name="kind"><see cref="ProofExportKeys.LAM"/> or <see cref="ProofExportKeys.FORALL"/>.</param>
    /// <param name="mark">The binder mark, 0 to 3.</param>
    /// <param name="body">The body.</param>
    /// <param name="name">The bound name.</param>
    /// <param name="type">The bound type.</param>
    /// <returns>True when the entry repeats an earlier one.</returns>
    public bool Binder(byte kind, int mark, ulong body, ulong name, ulong type)
    {
        return Part(ProofExportKeys.Key(ProofExportKeys.BINDER, name, type), out var binder)
               && Whole(ProofExportKeys.Key((byte)(kind + mark), binder, body));
    }

    /// <summary>A <c>let</c>.</summary>
    /// <param name="nondep">Whether it is marked as not dependent.</param>
    /// <param name="body">The body.</param>
    /// <param name="name">The bound name.</param>
    /// <param name="type">The bound type.</param>
    /// <param name="value">The bound value.</param>
    /// <returns>True when the entry repeats an earlier one.</returns>
    public bool Let(bool nondep, ulong body, ulong name, ulong type, ulong value)
    {
        return Part(ProofExportKeys.Key(ProofExportKeys.BINDER, name, type), out var binder)
               && Part(ProofExportKeys.Key(ProofExportKeys.LET_VALUE, binder, value), out var bound)
               && Whole(ProofExportKeys.Key(nondep ? ProofExportKeys.LET_NONDEP : ProofExportKeys.LET, bound, body));
    }

    /// <summary>A projection.</summary>
    /// <param name="number">The number of the field projected.</param>
    /// <param name="structure">The expression projected.</param>
    /// <param name="typeName">The structure's name.</param>
    /// <returns>True when the entry repeats an earlier one.</returns>
    public bool Proj(ulong number, ulong structure, ulong typeName)
    {
        return Part(ProofExportKeys.Key(ProofExportKeys.PROJ_OF, typeName, structure), out var of)
               && Scalar(number, out var symbol)
               && Whole(ProofExportKeys.Key(ProofExportKeys.PROJ, of, symbol));
    }

    /// <summary>A number literal or a string literal.</summary>
    /// <param name="kind"><see cref="ProofExportKeys.NAT_TEXT"/> or <see cref="ProofExportKeys.STR_TEXT"/>.</param>
    /// <param name="text">The digits, or the string read of its escapes.</param>
    /// <returns>True when the entry repeats an earlier one.</returns>
    public bool Literal(byte kind, ReadOnlySpan<byte> text)
    {
        return Text(kind, 0, text, out var repeated) && repeated;
    }

    /// <summary>Starts a constant: its levels follow one at a time (<see cref="ConstLevel"/>), then <see cref="ConstEnd"/>.</summary>
    /// <param name="name">The constant's name.</param>
    public void ConstStart(ulong name)
    {
        m_constAlive = !m_leftOut;
        m_constFirst = true;
        m_constPending = false;
        m_constLink = name;
    }

    /// <summary>The next level of the constant started.</summary>
    /// <param name="level">The level.</param>
    public void ConstLevel(ulong level)
    {
        if (m_constPending && m_constAlive)
        {
            m_constAlive = Part(ConstKey(ProofExportKeys.LEVELS_MORE), out m_constLink);
            m_constFirst = false;
        }

        m_constPending = true;
        m_constLevel = level;
    }

    /// <summary>Ends the constant started.</summary>
    /// <returns>True when the entry repeats an earlier one.</returns>
    public bool ConstEnd()
    {
        if (!m_constAlive)
            return false;

        if (!m_constPending)
            m_constLevel = 0;

        return Whole(ConstKey(m_constPending ? ProofExportKeys.LEVELS_LAST : ProofExportKeys.LEVELS_NONE));
    }

    #endregion

    #region Tools

    private ulong ConstKey(int mark)
    {
        return ProofExportKeys.Key(m_constFirst ? ProofExportKeys.CONST : ProofExportKeys.CONST_NEXT, m_constLink, ProofExportKeys.Level(m_constLevel, mark));
    }

    /// <summary>Puts the last key of an entry. True when it was there: the entry repeats an earlier one.</summary>
    private bool Whole(ulong key)
    {
        var table = m_table ?? Table();
        if (table == null)
            return false;

        if (table.TryAdd(key, out _, out var added))
            return !added;

        GiveUp(table.IsFull ? ProofRunWords.TABLE_FULL : ProofRunWords.PROBE_LIMIT);
        return false;
    }

    /// <summary>Puts a key inside a chain. False when the rule is left out.</summary>
    private bool Part(ulong key, out ulong slot)
    {
        slot = 0;
        var table = m_table ?? Table();
        if (table == null)
            return false;

        if (table.TryAdd(key, out var held, out _))
        {
            slot = held;
            return true;
        }

        GiveUp(table.IsFull ? ProofRunWords.TABLE_FULL : ProofRunWords.PROBE_LIMIT);
        return false;
    }

    /// <summary>The symbol of a number: itself when it is small, the slot of its chain otherwise. False when the rule is left out.</summary>
    private bool Scalar(ulong number, out ulong symbol)
    {
        symbol = number;
        if (number < ProofExportKeys.BIG)
            return true;

        if (!Part(ProofExportKeys.Key(ProofExportKeys.BIG_HIGH, number >> 36, (number >> 8) & (ProofExportKeys.BIG - 1)), out var high)
            || !Part(ProofExportKeys.Key(ProofExportKeys.BIG_LOW, high, number & 0xFF), out var low))
            return false;

        symbol = ProofExportKeys.BIG | low;
        return true;
    }

    /// <summary>Puts a text as a chain of keys, the last of them the last key of its entry. False when the rule is left out.</summary>
    private bool Text(byte kind, ulong first, ReadOnlySpan<byte> text, out bool repeated)
    {
        repeated = false;
        var table = m_table ?? Table();
        if (table == null)
            return false;

        while (true)
        {
            var last = text.Length <= ProofExportKeys.TEXT_BYTES;
            var chunk = last ? text : text[..ProofExportKeys.TEXT_BYTES];
            if (!table.TryAdd(ProofExportKeys.Key(kind, first, ProofExportKeys.Chunk(chunk, last)), out var slot, out var added))
            {
                GiveUp(table.IsFull ? ProofRunWords.TABLE_FULL : ProofRunWords.PROBE_LIMIT);
                return false;
            }

            if (last)
            {
                repeated = !added;
                return true;
            }

            text = text[ProofExportKeys.TEXT_BYTES..];
            kind = ProofExportKeys.TEXT_NEXT;
            first = slot;
        }
    }

    /// <summary>The table, made when it is first asked for; null once the rule is left out.</summary>
    private ProofExportTable? Table()
    {
        if (m_leftOut)
            return null;

        return m_table ??= new ProofExportTable(Slots, m_hash);
    }

    private void GiveUp(string reason)
    {
        // The first reason stands: once the rule is left out, nothing after asks the table again.
        m_skippedReason ??= reason;
        m_leftOut = true;
        if (m_table == null)
            return;

        m_keys = m_table.Keys;
        m_probes = m_table.Probes;
        m_table = null;
    }

    #endregion

    #region Properties

    /// <summary>Whether the rule has run over every entry so far.</summary>
    public bool Checked => !m_leftOut;

    /// <summary>
    /// Why the rule was left out: <see cref="ProofRunWords.ENTRIES_OVER_LIMIT"/> past the entries
    /// it covers, <see cref="ProofRunWords.TABLE_FULL"/> when the table was three quarters full,
    /// <see cref="ProofRunWords.PROBE_LIMIT"/> when its looks cost too much; null while it runs.
    /// </summary>
    public string? SkippedReason => m_leftOut ? m_skippedReason : null;

    /// <summary>The slots of the rule's table: decided when the rule starts, allocated when the first entry comes.</summary>
    public long Slots { get; }

    /// <summary>The keys the table holds, or held when the rule was left out.</summary>
    public long Keys => m_table?.Keys ?? m_keys;

    /// <summary>The slots the table's looks have read.</summary>
    public long Probes => m_table?.Probes ?? m_probes;

    #endregion
}
