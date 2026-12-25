using OutWit.Controller.AI.Proof.Delivery;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What the bytes of the nodes can make the server hold, in one place. A row is at most its message (1,024
/// characters, 3 bytes each), three digests and a few words: under 4 KiB, and the names of the axioms its
/// proof rests on, which are three for nearly every one and can be thousands for a text that calls a native
/// evaluation thousands of times. So a package of rows is held to 8 KiB an entry and 256 KiB more, a frame of
/// it is never longer than what is left of that, and one frame at a time is in memory. What is past a bound is
/// refused as the package that brought it, and the run goes on without it.
/// </summary>
internal static class ProofIntakeBounds
{
    #region Constants

    /// <summary>The bytes a package of rows may unpack to whatever it holds.</summary>
    public const int ROWS_BASE_BYTES = 256 << 10;

    /// <summary>The bytes more an entry of the package allows.</summary>
    public const int ROWS_ENTRY_BYTES = 8 << 10;

    /// <summary>How much longer than its rows a blob may be: a stream that did not shrink, and its header.</summary>
    public const int BLOB_SLACK_BYTES = 64 << 10;

    /// <summary>
    /// The most bytes of results one fan-out keeps, as they came: a section of the ledger is a blob, and a
    /// blob is held in memory while it is stored. The package that would pass it is refused.
    /// </summary>
    public const long FAN_OUT_BYTES = 1L << 30;

    /// <summary>
    /// How many times the budget of an item a row's heartbeats may say. The count is taken around the whole
    /// declaration, and Lean looks at its budget now and then and in several places, so an honest count can
    /// stand somewhat above it. Compiled code it runs (a decision procedure, a tactic of the library) looks at no budget
    /// at all and may count far more: a node says this much then, and a row that says more is none of a node's.
    /// </summary>
    public const int HEARTBEATS_OVER = 10;

    /// <summary>The heartbeats Lean counts for one of the option <c>maxHeartbeats</c>.</summary>
    public const long HEARTBEATS_UNIT = 1_000;

    /// <summary>The most seconds a row may say: more than any cap allows, and a number a document can add up.</summary>
    public const double MAX_SECONDS = 86_400;

    #endregion

    #region Functions

    /// <summary>The most heartbeats a row may say, in the unit Lean counts them in.</summary>
    /// <param name="budget">The budget of an item, as the option names it.</param>
    /// <returns>The heartbeats.</returns>
    public static long Heartbeats(long budget)
    {
        return budget * HEARTBEATS_UNIT * HEARTBEATS_OVER;
    }

    /// <summary>The most bytes the rows of a package may unpack to.</summary>
    /// <param name="entries">The entries of the package.</param>
    /// <returns>The bytes.</returns>
    public static long RowsBytes(int entries)
    {
        return ROWS_BASE_BYTES + (long)ROWS_ENTRY_BYTES * entries;
    }

    /// <summary>The most bytes the blob of a package's rows may have.</summary>
    /// <param name="entries">The entries of the package.</param>
    /// <returns>The bytes.</returns>
    public static long BlobBytes(int entries)
    {
        return RowsBytes(entries) + BLOB_SLACK_BYTES;
    }

    /// <summary>The most bytes the next frame of a package may have.</summary>
    /// <param name="left">What is left of the package's bound.</param>
    /// <returns>The bytes; never below 0.</returns>
    public static int FrameBytes(long left)
    {
        return (int)Math.Clamp(left - ProofPackageCodec.FRAME_HEAD_LENGTH, 0, ProofPackageCodec.MAX_ROW_FRAME_BYTES);
    }

    #endregion
}
