using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What a machine has for <c>check</c>, for the diagnostics, without starting a program of Lean's:
/// the toolchains and profiles the store holds whole, the free disk of the store's volume, the memory
/// and commit figures, and how many Lean processes they hold, with why. Numbers, versions, ids and
/// fixed words: no folder and no name of the machine.
/// </summary>
internal static class ProofProfileFacts
{
    #region Functions

    /// <summary>
    /// Reads the facts.
    /// </summary>
    /// <param name="store">The store.</param>
    /// <param name="machine">The machine's figures (<see cref="ProofDegreeMachine.Current"/>).</param>
    /// <returns>The diagnostics; what they say of the sandbox is the caller's.</returns>
    /// <exception cref="ArgumentNullException">The store or the machine is null.</exception>
    public static ProofRuntimeDiagnosticsData Read(ProofProfileStore store, ProofDegreeMachine machine)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(machine);

        var held = store.Held();
        var degree = ProofDegree.Of(machine);
        return new ProofRuntimeDiagnosticsData
        {
            ControllerVersion = ControllerBuildInfo.VERSION,
            Platform = ProofProfilePlatforms.Current,
            ToolchainsHeld = Ids(held, ProofProfilePartKind.Toolchain),
            ProfilesHeld = Ids(held, ProofProfilePartKind.Library),
            FreeDiskBytes = Math.Max(0, ProofProfileDisk.Free(store.Folder)),
            MemoryBytes = machine.TotalMemory,
            AvailableMemoryBytes = machine.AvailableMemory,
            CommitLimitBytes = machine.CommitLimit,
            CommitChargedBytes = machine.CommitCharge,
            CheckDegree = degree.Degree,
            DegreeReason = Word(degree.Limit, machine)
        };
    }

    /// <summary>
    /// The documents' word for what decided the degree.
    /// </summary>
    /// <param name="limit">What decided it.</param>
    /// <param name="machine">The machine's figures.</param>
    /// <returns>The word.</returns>
    public static string Word(ProofDegreeLimit limit, ProofDegreeMachine machine)
    {
        return limit switch
        {
            ProofDegreeLimit.Cores => ProofResultWords.CORES,
            ProofDegreeLimit.Ceiling => ProofResultWords.CAP,
            ProofDegreeLimit.Commit => ProofResultWords.COMMIT,
            _ => machine.TotalMemory > 0 ? ProofResultWords.MEMORY : ProofResultWords.NO_MEMORY
        };
    }

    #endregion

    #region Tools

    private static List<string> Ids(IEnumerable<ProofProfileHeld> held, ProofProfilePartKind kind)
    {
        return held.Where(part => part.Record.Kind == kind).Select(part => part.Record.Id).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
    }

    #endregion
}
