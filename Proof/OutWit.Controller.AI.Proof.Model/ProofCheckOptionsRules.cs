namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The defaults and the ceilings of a <c>check</c> run's options (<see cref="ProofCheckOptionsData"/>),
/// and the three things done with them: saying which options are out of range, putting them back
/// in range for a reader that reads a set all the same, and filling the defaults in. An option is
/// named here as the documents name it (<c>max_heartbeats</c>, <c>hard_cap_s</c>, ...).
/// </summary>
public static class ProofCheckOptionsRules
{
    #region Constants

    /// <summary><c>profile</c> when the options name none: the <c>check</c> profile the controller pins.</summary>
    public const string DEFAULT_PROFILE = "lean-4.36.0-mathlib-fc4f59e5";

    /// <summary><c>max_heartbeats</c> when the options name none: Lean's own default, and the challenge's budget.</summary>
    public const long DEFAULT_MAX_HEARTBEATS = 200_000;

    /// <summary>The greatest <c>max_heartbeats</c>.</summary>
    public const long MAX_HEARTBEATS = 2_000_000;

    /// <summary><c>hard_cap_s</c> when the options name none.</summary>
    public const int DEFAULT_HARD_CAP_SECONDS = 60;

    /// <summary>The greatest <c>hard_cap_s</c>.</summary>
    public const int MAX_HARD_CAP_SECONDS = 600;

    /// <summary><c>confirm_rate</c> of a new instance: every accepted item, when <c>confirm</c> is <c>sample</c> and nothing else is said.</summary>
    public const double DEFAULT_CONFIRM_RATE = 1;

    /// <summary><c>recheck_rate</c> of a new instance: one item in fifty of those settled on one machine's word, accepted ones and others apart, at least 50 a job of each.</summary>
    public const double DEFAULT_RECHECK_RATE = 0.02;

    /// <summary>The least share (<c>confirm_rate</c>, <c>recheck_rate</c>).</summary>
    public const double MIN_RATE = 0;

    /// <summary>The greatest share (<c>confirm_rate</c>, <c>recheck_rate</c>).</summary>
    public const double MAX_RATE = 1;

    /// <summary>
    /// The rule of each option, in the order the documents name them: whether its value is in
    /// range (0, where it means "not set", is), the sentence that says it is not, and how a reader
    /// that reads a set all the same puts the option back at the value that means its default.
    /// <see cref="Check"/> and <see cref="Readable"/> are both made of these, so a range is written
    /// once.
    /// </summary>
    private static readonly (Func<ProofCheckOptionsData, bool> InRange, string Problem, Action<ProofCheckOptionsData> Reset)[] RULES =
    [
        (options => options.MaxHeartbeats is >= 0 and <= MAX_HEARTBEATS, $"'max_heartbeats' must be between 1 and {MAX_HEARTBEATS}", options => options.MaxHeartbeats = 0),
        (options => options.HardCapSeconds is >= 0 and <= MAX_HARD_CAP_SECONDS, $"'hard_cap_s' must be between 1 and {MAX_HARD_CAP_SECONDS}", options => options.HardCapSeconds = 0),
        (options => ProofAxiomPolicyRules.InRange(options.PermittedAxioms), ProofAxiomPolicyRules.PROBLEM, options => options.PermittedAxioms = [.. ProofAxioms.STANDARD]),
        (options => Enum.IsDefined(options.Confirm), "'confirm' must be all or sample", options => options.Confirm = ProofConfirm.All),

        // Written so that a value that is no number at all is out of range too.
        (options => options.ConfirmRate >= MIN_RATE && options.ConfirmRate <= MAX_RATE, "'confirm_rate' must be between 0 and 1", options => options.ConfirmRate = DEFAULT_CONFIRM_RATE),
        (options => options.RecheckRate >= MIN_RATE && options.RecheckRate <= MAX_RATE, "'recheck_rate' must be between 0 and 1", options => options.RecheckRate = DEFAULT_RECHECK_RATE)
    ];

    #endregion

    #region Functions

    /// <summary>
    /// Says which options are out of range: one sentence an option, named as the documents name it.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The sentences; none when every option is in its range or not set.</returns>
    /// <exception cref="ArgumentNullException">There are no options.</exception>
    public static IReadOnlyList<string> Check(ProofCheckOptionsData options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return [.. RULES.Where(rule => !rule.InRange(options)).Select(rule => rule.Problem)];
    }

    /// <summary>
    /// The options a reader of an item set takes: the options themselves when every one is in its
    /// range, else a copy with each option that is out of range put back at the value that means
    /// its default, so that a preflight still reads the set and says what is wrong. Made of the same
    /// rules as <see cref="Check"/>: <c>Check(Readable(options))</c> is empty for any options.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>Options in range: the same instance when they were.</returns>
    /// <exception cref="ArgumentNullException">There are no options.</exception>
    public static ProofCheckOptionsData Readable(ProofCheckOptionsData options)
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
    /// Fills the defaults in: the profile, <c>max_heartbeats</c> and <c>hard_cap_s</c>, and writes
    /// the permitted axioms as a set (sorted by their bytes, each once), the form the documents and
    /// the keys hold. Nothing is checked here (<see cref="Check"/> does that).
    /// </summary>
    /// <param name="options">The options as given.</param>
    /// <returns>A copy with the defaults in place of what was not set.</returns>
    /// <exception cref="ArgumentNullException">There are no options.</exception>
    public static ProofCheckOptionsData Resolve(ProofCheckOptionsData options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var resolved = Copy(options);
        if (string.IsNullOrEmpty(resolved.Profile))
            resolved.Profile = DEFAULT_PROFILE;

        if (resolved.MaxHeartbeats == 0)
            resolved.MaxHeartbeats = DEFAULT_MAX_HEARTBEATS;

        if (resolved.HardCapSeconds == 0)
            resolved.HardCapSeconds = DEFAULT_HARD_CAP_SECONDS;

        resolved.PermittedAxioms = ProofAxioms.Canonical(resolved.PermittedAxioms);
        return resolved;
    }

    /// <summary>
    /// A copy that a reader of a stranger's document can make: a list the document left null is
    /// the default list in the copy, where a plain copy would throw.
    /// </summary>
    private static ProofCheckOptionsData Copy(ProofCheckOptionsData options)
    {
        return new ProofCheckOptionsData
        {
            Profile = options.Profile ?? "",
            MaxHeartbeats = options.MaxHeartbeats,
            HardCapSeconds = options.HardCapSeconds,
            PermittedAxioms = options.PermittedAxioms is null ? [.. ProofAxioms.STANDARD] : [.. options.PermittedAxioms],
            AllowNative = options.AllowNative,
            Confirm = options.Confirm,
            ConfirmRate = options.ConfirmRate,
            RecheckRate = options.RecheckRate
        };
    }

    #endregion
}
