namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// One step a preparation did: the part, what was done with it, how long it took, and what it
/// moved or held.
/// </summary>
internal sealed class ProofProfileStepReport
{
    #region Properties

    /// <summary>The part.</summary>
    public required ProofProfilePartKind Part { get; init; }

    /// <summary>What was done with it.</summary>
    public required ProofProfileStage Stage { get; init; }

    /// <summary>The step's seconds.</summary>
    public required double Seconds { get; init; }

    /// <summary>The bytes the step moved: fetched from the network, written by the unpacking, read, or built; 0 when none.</summary>
    public long Bytes { get; init; }

    /// <summary>The files the step wrote or read; 0 when none.</summary>
    public int Files { get; init; }

    /// <summary>The peak memory of the process trees the step ran, in bytes, the largest of them; 0 when it ran none.</summary>
    public long PeakMemory { get; init; }

    #endregion
}
