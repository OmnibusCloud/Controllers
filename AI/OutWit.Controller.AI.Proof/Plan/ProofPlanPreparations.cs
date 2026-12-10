using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// The entries a profile is made ready by on the pool ahead of a run: one for each machine that can take the
/// preparation, all alike, since no machine can be named or chosen. The fan-out gives equal entries to equal
/// machines one each, and a machine is not measured for this activity, so each gets its own. That is the plan
/// and no promise: a machine that comes or goes between the count and the fan-out, or a piece of work that is
/// sent again, leaves one machine with two entries, which costs nothing (the second finds the profile held),
/// and another with none. That one makes the profile ready with the first package it is given.
/// </summary>
internal static class ProofPlanPreparations
{
    #region Constants

    /// <summary>The most entries of a plan: the machines beyond them make the profile ready with their first package.</summary>
    public const int MAX_MACHINES = 1_024;

    /// <summary>The words of a profile that is not the controller's.</summary>
    public const string OTHER_PROFILE = "This controller does not have the profile that was named; it has '" + ProofProfilePins.ID + "'.";

    /// <summary>The words of a host that cannot count its machines.</summary>
    public const string UNKNOWN = "This host cannot say how many machines could make the profile ready, so nothing was sent. A machine that does not hold the profile makes it ready with its first package.";

    /// <summary>The words of a pool without a machine.</summary>
    public const string NO_MACHINE = "No machine of the pool can make the profile ready now: none runs Proof with the memory it needs, is there and is free to take work. Nothing was sent.";

    #endregion

    #region Functions

    /// <summary>
    /// Says the entries.
    /// </summary>
    /// <param name="profile">The profile's id as the job gives it; empty: the controller's own.</param>
    /// <param name="machines">How many machines can take the preparation; null when the host cannot say.</param>
    /// <returns>
    /// The profile's id, once for each machine, as a <see cref="List{T}"/>: the entries become a variable of the job,
    /// which a server keeps by the value's own type, and MemoryPack knows a list but not the type the compiler makes
    /// of a collection expression typed as an interface.
    /// </returns>
    /// <exception cref="InvalidOperationException">It is another profile, the host cannot say, or there is no machine.</exception>
    public static List<string> Of(string? profile, int? machines)
    {
        if (!string.IsNullOrEmpty(profile) && !string.Equals(profile, ProofProfilePins.ID, StringComparison.Ordinal))
            throw new InvalidOperationException(OTHER_PROFILE);

        return machines switch
        {
            null => throw new InvalidOperationException(UNKNOWN),
            < 1 => throw new InvalidOperationException(NO_MACHINE),
            _ => Enumerable.Repeat(ProofProfilePins.ID, Math.Min(machines.Value, MAX_MACHINES)).ToList()
        };
    }

    #endregion
}
