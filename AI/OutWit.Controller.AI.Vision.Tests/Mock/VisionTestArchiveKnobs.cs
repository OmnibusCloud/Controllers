namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// What <see cref="VisionTestArchive.Zip"/> writes wrong: each knob one way an archive is not Render's.
/// </summary>
internal sealed class VisionTestArchiveKnobs
{
    #region Properties

    /// <summary>The compression method of every entry (0, stored, is Render's; 8 is deflate).</summary>
    public ushort Method { get; init; }

    /// <summary>The general-purpose flags (0 is Render's; 8 announces a data descriptor).</summary>
    public ushort Flags { get; init; }

    /// <summary>The DOS time of every entry (0, midnight, is Render's).</summary>
    public ushort Time { get; init; }

    /// <summary>Every entry carries an extra field.</summary>
    public bool ExtraField { get; init; }

    /// <summary>Every central entry carries a comment.</summary>
    public bool EntryComment { get; init; }

    /// <summary>The archive carries a comment.</summary>
    public bool ArchiveComment { get; init; }

    /// <summary>The external attributes of every central entry (0 is Render's).</summary>
    public uint ExternalAttributes { get; init; }

    /// <summary>Every entry's CRC is off by one bit.</summary>
    public bool WrongCrc { get; init; }

    /// <summary>A byte follows every entry's data.</summary>
    public bool GapAfterEntries { get; init; }

    #endregion
}
