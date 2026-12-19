namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The ceilings of a <c>replay</c>'s options (<see cref="ProofReplayOptionsData"/>), and the three
/// things done with them: saying which options are out of range, putting them back in range for a
/// preflight that reads the rest all the same, and writing them as the run uses them. An option is
/// named here as the documents name it (<c>memory_cap_mb</c>, <c>wall_cap_min</c>, ...). Which
/// stages a form takes is the manifest's rule, not the options'.
/// </summary>
public static class ProofReplayOptionsRules
{
    #region Constants

    /// <summary>The greatest <c>memory_cap_mb</c>: the ceiling of every verification's cap, 24 GiB.</summary>
    public const int MAX_MEMORY_CAP_MB = 24_576;

    /// <summary>The greatest <c>wall_cap_min</c>: eight hours.</summary>
    public const int MAX_WALL_CAP_MINUTES = 480;

    /// <summary>
    /// The rule of each option, in the order the documents name them: whether its value is in
    /// range, the sentence that says it is not, and how a preflight that reads the rest all the
    /// same puts it back at the value that means its default. <see cref="Check"/> and
    /// <see cref="Readable"/> are both made of these, so a range is written once.
    /// </summary>
    private static readonly (Func<ProofReplayOptionsData, bool> InRange, string Problem, Action<ProofReplayOptionsData> Reset)[] RULES =
    [
        (options => Enum.IsDefined(options.Stages), "'stages' must be full, fast or both", options => options.Stages = ProofStages.Full),
        (options => ProofAxiomPolicyRules.InRange(options.PermittedAxioms), ProofAxiomPolicyRules.PROBLEM, options => options.PermittedAxioms = [.. ProofAxioms.STANDARD]),
        (options => options.MemoryCapMb is >= 0 and <= MAX_MEMORY_CAP_MB, $"'memory_cap_mb' must be between 0 and {MAX_MEMORY_CAP_MB}", options => options.MemoryCapMb = 0),
        (options => options.WallCapMinutes is >= 0 and <= MAX_WALL_CAP_MINUTES, $"'wall_cap_min' must be between 0 and {MAX_WALL_CAP_MINUTES}", options => options.WallCapMinutes = 0)
    ];

    #endregion

    #region Functions

    /// <summary>
    /// Says which options are out of range: one sentence an option, named as the documents name it.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The sentences; none when every option is in its range.</returns>
    /// <exception cref="ArgumentNullException">There are no options.</exception>
    public static IReadOnlyList<string> Check(ProofReplayOptionsData options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return [.. RULES.Where(rule => !rule.InRange(options)).Select(rule => rule.Problem)];
    }

    /// <summary>
    /// The options a preflight reads the rest with: the options themselves when every one is in
    /// its range, else a copy with each option that is out of range put back at the value that
    /// means its default. Made of the same rules as <see cref="Check"/>:
    /// <c>Check(Readable(options))</c> is empty for any options.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>Options in range: the same instance when they were.</returns>
    /// <exception cref="ArgumentNullException">There are no options.</exception>
    public static ProofReplayOptionsData Readable(ProofReplayOptionsData options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (RULES.All(rule => rule.InRange(options)))
            return options;

        var readable = Copy(options);
        foreach (var (inRange, _, reset) in RULES)
        {
            if (!inRange(readable))
                reset(readable);
        }

        return readable;
    }

    /// <summary>
    /// The options as a run uses them: the permitted axioms written as a set (sorted by their bytes,
    /// each once), the form the documents and the keys hold. A cap at 0 stays 0: it is computed
    /// from the export's size, per verification. Nothing is checked here (<see cref="Check"/> does
    /// that).
    /// </summary>
    /// <param name="options">The options as given.</param>
    /// <returns>A copy, as the run uses it.</returns>
    /// <exception cref="ArgumentNullException">There are no options.</exception>
    public static ProofReplayOptionsData Resolve(ProofReplayOptionsData options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var resolved = Copy(options);
        resolved.PermittedAxioms = ProofAxioms.Canonical(resolved.PermittedAxioms);
        return resolved;
    }

    /// <summary>
    /// A copy that a reader of a stranger's document can make: a list the document left null is
    /// the default list in the copy, where a plain copy would throw.
    /// </summary>
    private static ProofReplayOptionsData Copy(ProofReplayOptionsData options)
    {
        return new ProofReplayOptionsData
        {
            Stages = options.Stages,
            PermittedAxioms = options.PermittedAxioms is null ? [.. ProofAxioms.STANDARD] : [.. options.PermittedAxioms],
            AllowNative = options.AllowNative,
            MemoryCapMb = options.MemoryCapMb,
            WallCapMinutes = options.WallCapMinutes
        };
    }

    #endregion
}
