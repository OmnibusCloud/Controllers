namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// How a program of the toolchain went.
/// </summary>
internal sealed class ProofProfileToolRun
{
    #region Properties

    /// <summary>Why it did not do its work, in words without a folder of the machine; empty when it did.</summary>
    public string Failure { get; init; } = "";

    /// <summary>The seconds it took.</summary>
    public double Seconds { get; init; }

    /// <summary>The peak memory of its process tree, in bytes.</summary>
    public long PeakMemory { get; init; }

    /// <summary>Whether it did its work.</summary>
    public bool Succeeded => Failure.Length == 0;

    #endregion
}
