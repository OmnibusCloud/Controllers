namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// How an entry of an export is written as keys of the repeated-entry table
/// (<see cref="ProofExportTable"/>). A key is 64 bits: a kind (6 bits, never 0) and two symbols
/// of 29 bits each. A symbol is the index of a name, a level or an expression, the number of a
/// table slot, a small number, or a few bytes of text; the kind says which.
/// <para>
/// An entry that fits is one key. A longer one is a chain: each key but the first names the slot
/// of the key before it, and a slot names one key for as long as the table lives. So the last
/// key of an entry stands for the whole entry, exactly: two entries have the same last key only
/// when they are the same entry. The kinds of a last key and of a key inside a chain never
/// coincide, so a key inside a chain is never taken for an entry.
/// </para>
/// <para>
/// The indices fit because the rule covers at most 128 million entries (below 2^27), and the
/// slots because the largest table has 192 million (below 2^28).
/// </para>
/// </summary>
internal static class ProofExportKeys
{
    #region Constants

    /// <summary>A name with a text part. First symbol: the name it extends; second: the first bytes of the text. The last key of the name when the text ends in it.</summary>
    public const byte NAME_TEXT = 1;

    /// <summary>A name with a number part: the name it extends, the number. A last key.</summary>
    public const byte NAME_NUMBER = 2;

    /// <summary>The next bytes of a text: the slot of the key before, the bytes. The last key of what the text belongs to when the text ends in it (but for metadata).</summary>
    public const byte TEXT_NEXT = 3;

    /// <summary>The successor of a level: nothing, the level. A last key.</summary>
    public const byte LEVEL_SUCC = 4;

    /// <summary>The maximum of two levels. A last key.</summary>
    public const byte LEVEL_MAX = 5;

    /// <summary>The impredicative maximum of two levels. A last key.</summary>
    public const byte LEVEL_IMAX = 6;

    /// <summary>A level parameter: nothing, its name. A last key.</summary>
    public const byte LEVEL_PARAM = 7;

    /// <summary>A bound variable: nothing, its number. A last key.</summary>
    public const byte BVAR = 8;

    /// <summary>A sort: nothing, its level. A last key.</summary>
    public const byte SORT = 9;

    /// <summary>A constant: its name, its first level with a mark (none, the last, more follow). A last key unless more follow.</summary>
    public const byte CONST = 10;

    /// <summary>The next level of a constant: the slot of the key before, the level with a mark. A last key unless more follow.</summary>
    public const byte CONST_NEXT = 11;

    /// <summary>An application: the function, the argument. A last key.</summary>
    public const byte APP = 12;

    /// <summary>The name and the type a binder binds. Inside a chain.</summary>
    public const byte BINDER = 13;

    /// <summary>A lambda: the slot of its binder, its body. Four kinds, one for each binder mark (this one and the next three). A last key.</summary>
    public const byte LAM = 14;

    /// <summary>A dependent arrow: the slot of its binder, its body. Four kinds, as <see cref="LAM"/>. A last key.</summary>
    public const byte FORALL = 18;

    /// <summary>The binder of a <c>let</c> with its value: the slot of the binder, the value. Inside a chain.</summary>
    public const byte LET_VALUE = 22;

    /// <summary>A <c>let</c>: the slot of its binder and value, its body. A last key.</summary>
    public const byte LET = 23;

    /// <summary>A <c>let</c> marked as not dependent. A last key.</summary>
    public const byte LET_NONDEP = 24;

    /// <summary>What a projection projects: the structure's name, the expression. Inside a chain.</summary>
    public const byte PROJ_OF = 25;

    /// <summary>A projection: the slot of what it projects, the field's number. A last key.</summary>
    public const byte PROJ = 26;

    /// <summary>A number literal: nothing, the first bytes of its digits. The last key of the literal when the digits end in it.</summary>
    public const byte NAT_TEXT = 27;

    /// <summary>A string literal: nothing, its first bytes. The last key of the literal when the text ends in it.</summary>
    public const byte STR_TEXT = 28;

    /// <summary>The data of a metadata node: nothing, its first bytes. Inside a chain.</summary>
    public const byte MDATA_TEXT = 29;

    /// <summary>A metadata node: the slot of its data's last key, its expression. A last key.</summary>
    public const byte MDATA = 30;

    /// <summary>The upper 56 bits of a number that does not fit a symbol, in two halves. Inside a chain.</summary>
    public const byte BIG_HIGH = 31;

    /// <summary>A number that does not fit a symbol: the slot of its upper bits, its lowest 8 bits. Inside a chain.</summary>
    public const byte BIG_LOW = 32;

    /// <summary>A constant's level mark: the constant has no level.</summary>
    public const int LEVELS_NONE = 0;

    /// <summary>A constant's level mark: this level is the last.</summary>
    public const int LEVELS_LAST = 1;

    /// <summary>A constant's level mark: more levels follow.</summary>
    public const int LEVELS_MORE = 2;

    /// <summary>The bytes of a text one key holds.</summary>
    public const int TEXT_BYTES = 3;

    /// <summary>A number below this is a symbol as it is; a larger one is written as a chain and named by its slot with this bit set.</summary>
    public const ulong BIG = 1UL << 28;

    private const int KIND_SHIFT = 58;
    private const int SYMBOL_BITS = 29;
    private const int TEXT_MARK_SHIFT = 24;
    private const int LEVEL_MARK_SHIFT = 27;

    #endregion

    #region Functions

    /// <summary>
    /// Makes a key.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="first">The first symbol, below 2^29.</param>
    /// <param name="second">The second symbol, below 2^29.</param>
    /// <returns>The key: never 0, since no kind is.</returns>
    public static ulong Key(byte kind, ulong first, ulong second)
    {
        return ((ulong)kind << KIND_SHIFT) | (first << SYMBOL_BITS) | second;
    }

    /// <summary>
    /// The symbol of a part of a text: up to three bytes, and a mark that says whether the text
    /// goes on (0) or ends here with none, one, two or three bytes (1 to 4). The mark keeps a
    /// text apart from every text it is the start of.
    /// </summary>
    /// <param name="bytes">The bytes: at most <see cref="TEXT_BYTES"/>.</param>
    /// <param name="last">Whether the text ends with them.</param>
    /// <returns>The symbol.</returns>
    public static ulong Chunk(ReadOnlySpan<byte> bytes, bool last)
    {
        ulong value = 0;
        for (var index = 0; index < bytes.Length; index++)
            value |= (ulong)bytes[index] << (8 * index);

        var mark = last ? (ulong)bytes.Length + 1 : 0;
        return (mark << TEXT_MARK_SHIFT) | value;
    }

    /// <summary>
    /// The symbol of a level of a constant, with its mark.
    /// </summary>
    /// <param name="level">The level's index (0 with <see cref="LEVELS_NONE"/>).</param>
    /// <param name="mark"><see cref="LEVELS_NONE"/>, <see cref="LEVELS_LAST"/> or <see cref="LEVELS_MORE"/>.</param>
    /// <returns>The symbol.</returns>
    public static ulong Level(ulong level, int mark)
    {
        return ((ulong)mark << LEVEL_MARK_SHIFT) | level;
    }

    #endregion
}
