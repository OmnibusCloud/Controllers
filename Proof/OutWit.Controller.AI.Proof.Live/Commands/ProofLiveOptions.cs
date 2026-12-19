using System.Globalization;
using System.Reflection;
using System.Text.Json.Serialization;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Live.Commands;

/// <summary>
/// The options and the refusals as the tool prints them: an option by the name the documents give
/// it and as the controller resolves it (a value not set is shown as its default), a word of an
/// enum as the documents write it.
/// </summary>
internal static class ProofLiveOptions
{
    #region Functions

    /// <summary>The options of a check run as the controller will take them.</summary>
    /// <param name="options">The options as given.</param>
    /// <returns>One line.</returns>
    public static string Describe(ProofCheckOptionsData options)
    {
        var resolved = ProofCheckOptionsRules.Resolve(ProofCheckOptionsRules.Readable(options));
        return $"profile {resolved.Profile}, max_heartbeats {resolved.MaxHeartbeats}, hard_cap_s {resolved.HardCapSeconds}, axioms {string.Join(" ", resolved.PermittedAxioms)}, " +
               $"allow_native {Word(resolved.AllowNative)}, confirm {WordOf(resolved.Confirm)} ({Number(resolved.ConfirmRate)}), recheck_rate {Number(resolved.RecheckRate)}";
    }

    /// <summary>The options of a replay as the controller will take them.</summary>
    /// <param name="options">The options as given.</param>
    /// <returns>One line.</returns>
    public static string Describe(ProofReplayOptionsData options)
    {
        var resolved = ProofReplayOptionsRules.Resolve(ProofReplayOptionsRules.Readable(options));
        return $"stages {WordOf(resolved.Stages)}, axioms {string.Join(" ", resolved.PermittedAxioms)}, allow_native {Word(resolved.AllowNative)}, " +
               $"memory_cap_mb {(resolved.MemoryCapMb == 0 ? "from the export's size" : resolved.MemoryCapMb.ToString(CultureInfo.InvariantCulture))}, " +
               $"wall_cap_min {(resolved.WallCapMinutes == 0 ? "from the export's size" : resolved.WallCapMinutes.ToString(CultureInfo.InvariantCulture))}";
    }

    /// <summary>A refusal in one line: where it stands, the code, the construct and the reason.</summary>
    /// <param name="refusal">The refusal.</param>
    /// <returns>The line.</returns>
    public static string Describe(ProofRefusalData refusal)
    {
        var place = refusal.Row > 0 ? $"row {refusal.Row}{(refusal.Id.Length > 0 ? $" ({refusal.Id})" : "")}" : "the text";
        var field = refusal.Field.Length > 0 ? $", {refusal.Field}" : "";
        var line = refusal.Line > 0 ? $" line {refusal.Line}" : "";
        var construct = refusal.Construct.Length > 0 ? $" at `{refusal.Construct}`" : "";
        return $"{place}{field}{line}: {refusal.Code}{construct}: {refusal.Reason}";
    }

    /// <summary>
    /// The word of an enum's value as the documents write it: the name its
    /// <see cref="JsonStringEnumMemberNameAttribute"/> gives, else its name in lower case.
    /// </summary>
    /// <typeparam name="T">The enum.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>The word.</returns>
    public static string WordOf<T>(T value) where T : struct, Enum
    {
        var name = value.ToString();
        var field = typeof(T).GetField(name, BindingFlags.Public | BindingFlags.Static);
        return field?.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name ?? name.ToLowerInvariant();
    }

    /// <summary>
    /// Reads a word of an enum as the documents write it.
    /// </summary>
    /// <typeparam name="T">The enum.</typeparam>
    /// <param name="word">The word.</param>
    /// <param name="value">The value.</param>
    /// <returns>False when the word is none of the enum's.</returns>
    public static bool TryWord<T>(string word, out T value) where T : struct, Enum
    {
        foreach (var candidate in Enum.GetValues<T>())
        {
            if (string.Equals(WordOf(candidate), word, StringComparison.Ordinal))
            {
                value = candidate;
                return true;
            }
        }

        value = default;
        return false;
    }

    /// <summary>The words of an enum, for a usage line.</summary>
    /// <typeparam name="T">The enum.</typeparam>
    /// <returns>The words parted by bars.</returns>
    public static string Words<T>() where T : struct, Enum
    {
        return string.Join("|", Enum.GetValues<T>().Select(WordOf));
    }

    #endregion

    #region Tools

    private static string Word(bool value)
    {
        return value ? "true" : "false";
    }

    private static string Number(double value)
    {
        return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    #endregion
}
