namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// What a build of the controller's own Lean module came to.
/// </summary>
internal sealed class ProofLeanPreludeBuild
{
    #region Properties

    /// <summary>Whether Lean built the module.</summary>
    public required bool Built { get; init; }

    /// <summary>The compiled module's path; empty when it was not built.</summary>
    public string Compiled { get; init; } = "";

    /// <summary>The compiled module's SHA-256, in lower-case hex; empty when it was not built.</summary>
    public string Sha256 { get; init; } = "";

    /// <summary>The seconds the build took.</summary>
    public double Seconds { get; init; }

    /// <summary>The peak memory of the build's process tree, in bytes.</summary>
    public long PeakMemory { get; init; }

    /// <summary>What Lean said while it built, cut to a bound.</summary>
    public string Said { get; init; } = "";

    #endregion
}
