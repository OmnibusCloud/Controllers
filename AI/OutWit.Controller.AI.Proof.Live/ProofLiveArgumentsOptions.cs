using System.Globalization;
using OutWit.Controller.AI.Proof.Live.Commands;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Live;

/// <summary>
/// The options of a check run and of a replay on the command line, each by the name the options
/// document gives it. A value of the wrong shape (no number where a number is asked for, a word
/// that is none of the option's) is refused with a sentence; a number out of its range is not:
/// that is the controller's rule, which <c>run</c> and <c>replay</c> apply before they send
/// anything, and which a preflight says in the controller's words.
/// </summary>
internal static class ProofLiveArgumentsOptions
{
    #region Constants

    /// <summary><c>profile</c>: the check profile's id; for <c>prepare</c>, the profile to prepare.</summary>
    public const string PROFILE = "--profile";

    /// <summary><c>max_heartbeats</c>.</summary>
    public const string MAX_HEARTBEATS = "--max-heartbeats";

    /// <summary><c>hard_cap_s</c>.</summary>
    public const string HARD_CAP = "--hard-cap";

    /// <summary><c>permitted_axioms</c>: names parted by commas; <c>none</c> permits none.</summary>
    public const string AXIOMS = "--axioms";

    /// <summary><c>confirm</c>: <c>all</c> or <c>sample</c>.</summary>
    public const string CONFIRM = "--confirm";

    /// <summary><c>confirm_rate</c>.</summary>
    public const string CONFIRM_RATE = "--confirm-rate";

    /// <summary><c>recheck_rate</c>.</summary>
    public const string RECHECK_RATE = "--recheck-rate";

    /// <summary><c>stages</c>: <c>full</c>, <c>fast</c> or <c>both</c>.</summary>
    public const string STAGES = "--stages";

    /// <summary><c>memory_cap_mb</c>.</summary>
    public const string MEMORY_CAP = "--memory-cap";

    /// <summary><c>wall_cap_min</c>.</summary>
    public const string WALL_CAP = "--wall-cap";

    /// <summary>The word of <see cref="AXIOMS"/> that permits no axiom.</summary>
    public const string NO_AXIOMS = "none";

    /// <summary>The options of a check run and of its preflight.</summary>
    public static readonly string[] CHECK = [PROFILE, MAX_HEARTBEATS, HARD_CAP, AXIOMS, ProofLiveArguments.ALLOW_NATIVE, CONFIRM, CONFIRM_RATE, RECHECK_RATE];

    /// <summary>The options of a replay and of its preflight.</summary>
    public static readonly string[] REPLAY = [STAGES, AXIOMS, ProofLiveArguments.ALLOW_NATIVE, MEMORY_CAP, WALL_CAP];

    #endregion

    #region Functions

    /// <summary>
    /// Reads the options of a check run.
    /// </summary>
    /// <param name="values">The options given, by their names.</param>
    /// <param name="error">Why a value is refused; null when every one was read.</param>
    /// <returns>The options; null when a value is refused.</returns>
    public static ProofCheckOptionsData? Check(IReadOnlyDictionary<string, string> values, out string? error)
    {
        var options = new ProofCheckOptionsData
        {
            Profile = values.GetValueOrDefault(PROFILE) ?? "",
            AllowNative = values.ContainsKey(ProofLiveArguments.ALLOW_NATIVE)
        };

        if (!TryLong(values, MAX_HEARTBEATS, out var heartbeats, out error) || !TryInt(values, HARD_CAP, out var hardCap, out error))
            return null;

        options.MaxHeartbeats = heartbeats;
        options.HardCapSeconds = hardCap;

        if (values.TryGetValue(AXIOMS, out var axioms))
            options.PermittedAxioms = Axioms(axioms);

        if (values.TryGetValue(CONFIRM, out var confirm))
        {
            if (!ProofLiveOptions.TryWord<ProofConfirm>(confirm, out var mode))
            {
                error = $"{CONFIRM} must be {ProofLiveOptions.Words<ProofConfirm>()}, not '{Shown(confirm)}'";
                return null;
            }

            options.Confirm = mode;
        }

        if (!TryRate(values, CONFIRM_RATE, options.ConfirmRate, out var confirmRate, out error) || !TryRate(values, RECHECK_RATE, options.RecheckRate, out var recheckRate, out error))
            return null;

        options.ConfirmRate = confirmRate;
        options.RecheckRate = recheckRate;
        return options;
    }

    /// <summary>
    /// Reads the options of a replay.
    /// </summary>
    /// <param name="values">The options given, by their names.</param>
    /// <param name="error">Why a value is refused; null when every one was read.</param>
    /// <returns>The options; null when a value is refused.</returns>
    public static ProofReplayOptionsData? Replay(IReadOnlyDictionary<string, string> values, out string? error)
    {
        var options = new ProofReplayOptionsData { AllowNative = values.ContainsKey(ProofLiveArguments.ALLOW_NATIVE) };
        if (values.TryGetValue(STAGES, out var stages))
        {
            if (!ProofLiveOptions.TryWord<ProofStages>(stages, out var chosen))
            {
                error = $"{STAGES} must be {ProofLiveOptions.Words<ProofStages>()}, not '{Shown(stages)}'";
                return null;
            }

            options.Stages = chosen;
        }

        if (values.TryGetValue(AXIOMS, out var axioms))
            options.PermittedAxioms = Axioms(axioms);

        if (!TryInt(values, MEMORY_CAP, out var memory, out error) || !TryInt(values, WALL_CAP, out var wall, out error))
            return null;

        options.MemoryCapMb = memory;
        options.WallCapMinutes = wall;
        return options;
    }

    #endregion

    #region Tools

    /// <summary>The axioms of a policy: names parted by commas, or <see cref="NO_AXIOMS"/> for none.</summary>
    private static List<string> Axioms(string text)
    {
        return text == NO_AXIOMS ? [] : [.. text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
    }

    private static bool TryLong(IReadOnlyDictionary<string, string> values, string name, out long number, out string? error)
    {
        error = null;
        number = 0;
        if (!values.TryGetValue(name, out var text) || long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number))
            return true;

        error = $"{name} must be a whole number, not '{Shown(text)}'";
        return false;
    }

    private static bool TryInt(IReadOnlyDictionary<string, string> values, string name, out int number, out string? error)
    {
        error = null;
        number = 0;
        if (!values.TryGetValue(name, out var text) || int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number))
            return true;

        error = $"{name} must be a whole number of at most 10 digits, not '{Shown(text)}'";
        return false;
    }

    private static bool TryRate(IReadOnlyDictionary<string, string> values, string name, double absent, out double rate, out string? error)
    {
        error = null;
        rate = absent;
        if (!values.TryGetValue(name, out var text))
            return true;

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out rate) && double.IsFinite(rate))
            return true;

        error = $"{name} must be a number, not '{Shown(text)}'";
        return false;
    }

    private static string Shown(string text)
    {
        return text.Length <= 64 ? text : text[..64];
    }

    #endregion
}
