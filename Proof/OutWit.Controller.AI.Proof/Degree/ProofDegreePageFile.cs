namespace OutWit.Controller.AI.Proof.Degree;

/// <summary>
/// One page file of a Windows machine, as the system states it: its size now, how much of it is
/// in use, the bounds it may grow and shrink between (0 when the system does not state them), and
/// the room on its volume. Sizes in bytes. The file's name is not kept, only its volume's figures.
/// </summary>
internal sealed class ProofDegreePageFile
{
    #region Properties

    /// <summary>Its size now.</summary>
    public required long Current { get; init; }

    /// <summary>How much of it is in use now.</summary>
    public long InUse { get; init; }

    /// <summary>The most of it that was ever in use.</summary>
    public long Peak { get; init; }

    /// <summary>The least it is kept at; 0 when the system does not state it.</summary>
    public long Minimum { get; init; }

    /// <summary>The most it may grow to; 0 when the system does not state it.</summary>
    public long Maximum { get; init; }

    /// <summary>The free room on its volume.</summary>
    public long VolumeFree { get; init; }

    /// <summary>The size of its volume.</summary>
    public long VolumeSize { get; init; }

    #endregion
}
