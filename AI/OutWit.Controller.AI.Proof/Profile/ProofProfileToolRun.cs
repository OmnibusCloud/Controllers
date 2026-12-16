namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// How a program of the toolchain went.
/// </summary>
internal sealed class ProofProfileToolRun
{
    #region Functions

    /// <summary>
    /// The failure of what the program was run for: the disk's when it said the volume is full, its own otherwise.
    /// </summary>
    /// <param name="what">What could not be done, in words without a path.</param>
    /// <returns>The exception, to be thrown.</returns>
    public ProofProfileException Fault(string what)
    {
        return new ProofProfileException(IsDiskFull ? ProofProfileFault.Disk : ProofProfileFault.Program, what + ": " + Failure);
    }

    #endregion

    #region Properties

    /// <summary>Why it did not do its work, in words without a folder of the machine; empty when it did.</summary>
    public string Failure { get; init; } = "";

    /// <summary>Whether it said that the volume it wrote to is full.</summary>
    public bool IsDiskFull { get; init; }

    /// <summary>The seconds it took.</summary>
    public double Seconds { get; init; }

    /// <summary>The peak memory of its process tree, in bytes.</summary>
    public long PeakMemory { get; init; }

    /// <summary>Whether it did its work.</summary>
    public bool Succeeded => Failure.Length == 0;

    #endregion
}
