namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// The least memory a machine must report to be sent an activity, in MiB: what the planner holds its
/// figures to. Whether a machine can run the work at the moment it arrives the node itself asks
/// (<see cref="Degree.ProofDegreeAdmission"/>).
/// </summary>
internal static class ProofNodeNeeds
{
    #region Constants

    /// <summary>For work that holds the profile: 15 GiB, which a machine sold as 16 GB reports.</summary>
    public const int PROFILE_RAM_MB = 15_360;

    /// <summary>For work that holds the toolchain alone: 4 GiB.</summary>
    public const int TOOLCHAIN_RAM_MB = 4_096;

    #endregion
}
