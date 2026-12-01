namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// How much the pre-check takes before it refuses an export. The constants are the ceilings of a
/// submitted export; a limits object can only lower them (a value above its ceiling, or below 1,
/// is brought back into the range), so no caller reads an export under looser bounds than these.
/// Every limit is counted while reading: an export past one of them costs no more than the part
/// read up to it.
/// </summary>
public sealed class ProofExportLimits
{
    #region Constants

    /// <summary>The longest line, in bytes without its line break: 16 MiB.</summary>
    public const int LINE_BYTES = 16 * 1024 * 1024;

    /// <summary>The most digits of a number literal.</summary>
    public const int LITERAL_DIGITS = 100_000;

    /// <summary>The deepest term: the longest chain of expressions, one inside the other.</summary>
    public const int TERM_DEPTH = 16_384;

    /// <summary>The deepest nesting of objects and arrays in one line.</summary>
    public const int JSON_DEPTH = 16;

    /// <summary>The most bytes of an export, decompressed: 16 GiB.</summary>
    public const long EXPORT_BYTES = 16L * 1024 * 1024 * 1024;

    /// <summary>The most lines of an export.</summary>
    public const long EXPORT_LINES = 300_000_000;

    /// <summary>The most bytes of an export's compressed form: no more than the export itself may have.</summary>
    public const long BLOB_BYTES = EXPORT_BYTES;

    /// <summary>The most names, levels and expressions the repeated-entry rule covers: past them the rule is left out.</summary>
    public const long DUPLICATE_ENTRIES = 128_000_000;

    /// <summary>The largest window of a compressed export, as a power of two: 128 MiB, the bound a zstd decoder has unless told otherwise.</summary>
    public const int ZSTD_WINDOW_LOG = 27;

    /// <summary>The most theorems an export is held to.</summary>
    public const int THEOREMS = 64;

    /// <summary>The longest name of a theorem an export is held to, in bytes of UTF-8.</summary>
    public const int THEOREM_NAME_BYTES = 1_000;

    /// <summary>
    /// The most parts the names of the theorems an export is held to have together, a start that
    /// several names share counted once: the places of the tree the names are kept in.
    /// </summary>
    public const int THEOREM_PARTS = 32_766;

    /// <summary>The longest value of the meta line (a name, a version, a git hash), in characters.</summary>
    public const int META_CHARACTERS = 64;

    #endregion

    #region Fields

    private readonly int m_maxLineBytes = LINE_BYTES;
    private readonly int m_maxLiteralDigits = LITERAL_DIGITS;
    private readonly int m_maxTermDepth = TERM_DEPTH;
    private readonly int m_maxJsonDepth = JSON_DEPTH;
    private readonly long m_maxBytes = EXPORT_BYTES;
    private readonly long m_maxLines = EXPORT_LINES;
    private readonly long m_maxBlobBytes = BLOB_BYTES;
    private readonly long m_maxDuplicateEntries = DUPLICATE_ENTRIES;

    #endregion

    #region Properties

    /// <summary>The ceilings of a submitted export.</summary>
    public static ProofExportLimits Default { get; } = new();

    /// <summary>The longest line, in bytes without its line break.</summary>
    public int MaxLineBytes
    {
        get => m_maxLineBytes;
        init => m_maxLineBytes = Math.Clamp(value, 1, LINE_BYTES);
    }

    /// <summary>The most digits of a number literal.</summary>
    public int MaxLiteralDigits
    {
        get => m_maxLiteralDigits;
        init => m_maxLiteralDigits = Math.Clamp(value, 1, LITERAL_DIGITS);
    }

    /// <summary>The deepest term.</summary>
    public int MaxTermDepth
    {
        get => m_maxTermDepth;
        init => m_maxTermDepth = Math.Clamp(value, 1, TERM_DEPTH);
    }

    /// <summary>The deepest nesting of objects and arrays in one line.</summary>
    public int MaxJsonDepth
    {
        get => m_maxJsonDepth;
        init => m_maxJsonDepth = Math.Clamp(value, 1, JSON_DEPTH);
    }

    /// <summary>The most bytes of the export, decompressed.</summary>
    public long MaxBytes
    {
        get => m_maxBytes;
        init => m_maxBytes = Math.Clamp(value, 1, EXPORT_BYTES);
    }

    /// <summary>The most lines of the export.</summary>
    public long MaxLines
    {
        get => m_maxLines;
        init => m_maxLines = Math.Clamp(value, 1, EXPORT_LINES);
    }

    /// <summary>The most bytes of the export's compressed form.</summary>
    public long MaxBlobBytes
    {
        get => m_maxBlobBytes;
        init => m_maxBlobBytes = Math.Clamp(value, 1, BLOB_BYTES);
    }

    /// <summary>The most names, levels and expressions the repeated-entry rule covers.</summary>
    public long MaxDuplicateEntries
    {
        get => m_maxDuplicateEntries;
        init => m_maxDuplicateEntries = Math.Clamp(value, 1, DUPLICATE_ENTRIES);
    }

    #endregion
}
