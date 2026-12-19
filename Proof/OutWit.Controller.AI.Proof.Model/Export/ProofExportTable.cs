namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// The table of the repeated-entry rule: a set of 64-bit keys in one array, sized once and never
/// grown. A key is the entry itself, written into 64 bits (<see cref="ProofExportKeys"/>), not a
/// hash of it: two keys are equal only when what they stand for is equal. A hash decides only
/// where a key is looked for; two keys with the same hash cost a longer look and change no
/// answer.
/// <para>
/// A key stays in the slot it was put in, so the slot's number names the key for as long as the
/// table lives: a longer entry is written as a chain of keys, each naming the slot of the one
/// before.
/// </para>
/// <para>
/// The table gives up, and says so, when it is three quarters full, or when its looks have cost
/// more than <see cref="PROBES_A_KEY"/> slots a key on the whole run: an export made to send
/// every key to the same place costs that much and no more.
/// </para>
/// </summary>
internal sealed class ProofExportTable
{
    #region Constants

    /// <summary>The bytes of one slot.</summary>
    public const int SLOT_BYTES = sizeof(ulong);

    /// <summary>The most slots a run's looks may cost for every key the table holds, on average.</summary>
    public const int PROBES_A_KEY = 16;

    /// <summary>The slots a run's looks may cost beside that: what a table of a few keys needs.</summary>
    public const int PROBES_SLACK = 4_096;

    // The table takes keys until three quarters of it are full.
    private const int FULL_NUMERATOR = 3;
    private const int FULL_DENOMINATOR = 4;

    // A small export gets three slots for every four of its bytes. An entry takes at least two
    // bytes of its line for every key it needs, so such a table is never more than two thirds
    // full: no export of that size can fill it.
    private const int SURE_NUMERATOR = 3;
    private const int SURE_DENOMINATOR = 4;

    // A large export gets a slot for every 34 of its bytes, and BASE_SLOTS beside them. The
    // exports measured need a key for every 49 to 52 bytes (an entry for about every 54, 1.05 to
    // 1.10 keys an entry), which leaves such a table about two thirds full.
    private const int BYTES_A_SLOT = 34;

    // The slots a large export gets beside those of its size, and the whole table of an export
    // whose size is not stated: 32 MiB.
    private const long BASE_SLOTS = 1L << 22;

    private const int LEAST_SLOTS = 16;

    // The largest table: three slots for every two entries the rule may cover.
    private const int SLOTS_NUMERATOR = 3;
    private const int SLOTS_DENOMINATOR = 2;

    private const ulong MIX_FIRST = 0xBF58476D1CE4E5B9UL;
    private const ulong MIX_SECOND = 0x94D049BB133111EBUL;

    #endregion

    #region Fields

    private readonly ulong[] m_slots;
    private readonly long m_maxKeys;
    private readonly Func<ulong, ulong>? m_hash;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes an empty table.
    /// </summary>
    /// <param name="slots">How many slots it has (<see cref="SlotsFor"/>).</param>
    /// <param name="hash">A hash in place of the table's own, for a test that forces collisions; null: <see cref="Mix"/>.</param>
    public ProofExportTable(long slots, Func<ulong, ulong>? hash = null)
    {
        m_slots = new ulong[slots];
        m_maxKeys = slots * FULL_NUMERATOR / FULL_DENOMINATOR;
        m_hash = hash;
    }

    #endregion

    #region Functions

    /// <summary>
    /// How many slots the table of an export has: decided by the size its submitter states,
    /// before any entry is read.
    /// </summary>
    /// <param name="statedBytes">The size of the export, decompressed; 0 or less: not stated.</param>
    /// <param name="maxEntries">The most entries the rule covers.</param>
    /// <returns>The slots; <see cref="SLOT_BYTES"/> bytes each.</returns>
    public static long SlotsFor(long statedBytes, long maxEntries)
    {
        var most = Math.Max(LEAST_SLOTS, maxEntries / SLOTS_DENOMINATOR * SLOTS_NUMERATOR);
        if (statedBytes <= 0)
            return Math.Min(BASE_SLOTS, most);

        var sure = statedBytes / SURE_DENOMINATOR * SURE_NUMERATOR + LEAST_SLOTS;
        var large = statedBytes / BYTES_A_SLOT + BASE_SLOTS;
        return Math.Clamp(Math.Min(sure, large), LEAST_SLOTS, most);
    }

    /// <summary>
    /// Looks a key up, and puts it into the table when it is not there.
    /// </summary>
    /// <param name="key">The key; never 0.</param>
    /// <param name="slot">The slot the key is in.</param>
    /// <param name="added">True when the key was not in the table before.</param>
    /// <returns>False when the table gave up: it is full, or its looks have cost too much. The key is then neither found nor put.</returns>
    public bool TryAdd(ulong key, out uint slot, out bool added)
    {
        var index = Home(key);
        while (true)
        {
            Probes++;
            var held = m_slots[index];
            if (held == key)
            {
                slot = index;
                added = false;
                return true;
            }

            if (held == 0)
            {
                if (Keys >= m_maxKeys)
                    break;

                m_slots[index] = key;
                Keys++;
                slot = index;
                added = true;
                return true;
            }

            if (Probes > PROBES_SLACK + PROBES_A_KEY * Keys)
                break;

            index++;
            if (index == m_slots.Length)
                index = 0;
        }

        slot = 0;
        added = false;
        return false;
    }

    /// <summary>
    /// The table's own hash: the finishing steps of SplitMix64, a fixed function of the key and
    /// of nothing else.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>64 bits that decide where the key is looked for.</returns>
    public static ulong Mix(ulong key)
    {
        key ^= key >> 30;
        key *= MIX_FIRST;
        key ^= key >> 27;
        key *= MIX_SECOND;
        key ^= key >> 31;
        return key;
    }

    private uint Home(ulong key)
    {
        var hash = m_hash == null ? Mix(key) : m_hash(key);
        return (uint)Math.BigMul(hash, (ulong)m_slots.Length, out _);
    }

    #endregion

    #region Properties

    /// <summary>How many slots the table has.</summary>
    public long Slots => m_slots.Length;

    /// <summary>How many keys the table holds.</summary>
    public long Keys { get; private set; }

    /// <summary>Whether the table holds as many keys as it takes: three quarters of its slots.</summary>
    public bool IsFull => Keys >= m_maxKeys;

    /// <summary>How many slots the looks of the run have read.</summary>
    public long Probes { get; private set; }

    #endregion
}
