using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// How the writers put the values of a document down, the same way in every document: compact
/// JSON, a time in seconds with at most three decimals, a null where a value was not made, a count
/// by word with every word of its list in the list's order (a zero included), the options as the
/// run resolved them, and a message only as <see cref="ProofDocumentText"/> keeps it.
/// </summary>
internal static class ProofJsonOut
{
    #region Constants

    /// <summary>Compact JSON, as every document is written.</summary>
    public static readonly JsonWriterOptions OPTIONS = new() { Indented = false };

    /// <summary>The bytes a writer gathers before it hands them on.</summary>
    public const int FLUSH_BYTES = 128 * 1024;

    private const int SECONDS_DECIMALS = 3;

    #endregion

    #region Functions

    /// <summary>Writes a time in seconds, rounded to three decimals, or null.</summary>
    public static void Seconds(Utf8JsonWriter writer, string name, double? seconds)
    {
        if (seconds is { } value && double.IsFinite(value))
            writer.WriteNumber(name, Math.Round(value, SECONDS_DECIMALS, MidpointRounding.AwayFromZero));
        else
            writer.WriteNull(name);
    }

    /// <summary>Writes a share (a rate between 0 and 1) as the number it is.</summary>
    public static void Share(Utf8JsonWriter writer, string name, double share)
    {
        writer.WriteNumber(name, double.IsFinite(share) ? share : 0);
    }

    /// <summary>Writes a whole number, or null.</summary>
    public static void Number(Utf8JsonWriter writer, string name, long? value)
    {
        if (value is { } number)
            writer.WriteNumber(name, number);
        else
            writer.WriteNull(name);
    }

    /// <summary>Writes a text, or null.</summary>
    public static void Text(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
            writer.WriteNull(name);
        else
            writer.WriteString(name, value);
    }

    /// <summary>Writes a flag, or null.</summary>
    public static void Flag(Utf8JsonWriter writer, string name, bool? value)
    {
        if (value is { } flag)
            writer.WriteBoolean(name, flag);
        else
            writer.WriteNull(name);
    }

    /// <summary>Writes a message as a document may carry it.</summary>
    public static void Message(Utf8JsonWriter writer, string name, string? message)
    {
        writer.WriteString(name, ProofDocumentText.Kept(message));
    }

    /// <summary>Writes a list of texts, in its order; an empty list for none.</summary>
    public static void Texts(Utf8JsonWriter writer, string name, IEnumerable<string>? values)
    {
        writer.WriteStartArray(name);
        foreach (var value in values ?? [])
            writer.WriteStringValue(value);

        writer.WriteEndArray();
    }

    /// <summary>Writes a list of texts, in its order, or null.</summary>
    public static void TextsOrNull(Utf8JsonWriter writer, string name, IEnumerable<string>? values)
    {
        if (values is null)
            writer.WriteNull(name);
        else
            Texts(writer, name, values);
    }

    /// <summary>Writes a list of whole numbers, in its order.</summary>
    public static void Numbers(Utf8JsonWriter writer, string name, IEnumerable<int> values)
    {
        writer.WriteStartArray(name);
        foreach (var value in values)
        {
            writer.WriteNumberValue(value);
            if (writer.BytesPending >= FLUSH_BYTES)
                writer.Flush();
        }

        writer.WriteEndArray();
    }

    /// <summary>Writes a count by word: every word of the list, in its order, a word not counted at 0.</summary>
    public static void Counts(Utf8JsonWriter writer, string name, IReadOnlyList<string> words, IReadOnlyDictionary<string, int> counts)
    {
        writer.WriteStartObject(name);
        foreach (var word in words)
            writer.WriteNumber(word, counts.GetValueOrDefault(word));

        writer.WriteEndObject();
    }

    /// <summary>Writes a count by word from a list of counts: every word of the list, in its order.</summary>
    public static void Counts(Utf8JsonWriter writer, string name, IReadOnlyList<string> words, IEnumerable<ProofCountData>? counts)
    {
        Counts(writer, name, words, Tally(counts));
    }

    /// <summary>A list of counts as a count by name; a name met twice is counted together.</summary>
    public static Dictionary<string, int> Tally(IEnumerable<ProofCountData>? counts)
    {
        var tally = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var count in counts ?? [])
            tally[count.Name ?? ""] = tally.GetValueOrDefault(count.Name ?? "") + count.Count;

        return tally;
    }

    /// <summary>Writes the options of a <c>check</c> run as the run resolved them, by the documents' names.</summary>
    public static void Options(Utf8JsonWriter writer, string name, ProofCheckOptionsData options)
    {
        var resolved = ProofCheckOptionsRules.Resolve(options);

        writer.WriteStartObject(name);
        writer.WriteString("profile", resolved.Profile);
        writer.WriteNumber("max_heartbeats", resolved.MaxHeartbeats);
        writer.WriteNumber("hard_cap_s", resolved.HardCapSeconds);
        Texts(writer, "permitted_axioms", resolved.PermittedAxioms);
        writer.WriteBoolean("allow_native", resolved.AllowNative);
        writer.WriteString("confirm", Confirm(resolved.Confirm));
        Share(writer, "confirm_rate", resolved.ConfirmRate);
        Share(writer, "recheck_rate", resolved.RecheckRate);
        writer.WriteEndObject();
    }

    /// <summary>Writes the options of a <c>replay</c> as the run resolved them, by the documents' names.</summary>
    public static void Options(Utf8JsonWriter writer, string name, ProofReplayOptionsData options)
    {
        var resolved = ProofReplayOptionsRules.Resolve(options);

        writer.WriteStartObject(name);
        writer.WriteString("stages", Stages(resolved.Stages));
        Texts(writer, "permitted_axioms", resolved.PermittedAxioms);
        writer.WriteBoolean("allow_native", resolved.AllowNative);
        writer.WriteNumber("memory_cap_mb", resolved.MemoryCapMb);
        writer.WriteNumber("wall_cap_min", resolved.WallCapMinutes);
        writer.WriteEndObject();
    }

    /// <summary>The word of the option <c>confirm</c>.</summary>
    public static string Confirm(ProofConfirm confirm)
    {
        return confirm == ProofConfirm.Sample ? ProofRunWords.SAMPLE : ProofRunWords.ALL;
    }

    /// <summary>The word of the option <c>stages</c>.</summary>
    public static string Stages(ProofStages stages)
    {
        return stages switch
        {
            ProofStages.Fast => ProofRunWords.FAST,
            ProofStages.Both => ProofRunWords.BOTH,
            _ => ProofRunWords.FULL
        };
    }

    /// <summary>Whether a text is a SHA-256 as the documents write one: 64 lower-case hexadecimal digits.</summary>
    public static bool IsDigest(string? text)
    {
        return text is { Length: 64 } && text.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
    }

    /// <summary>Writes the pre-check's verdict and counts, or null.</summary>
    public static void Precheck(Utf8JsonWriter writer, string name, ProofExportCheckData? precheck)
    {
        if (precheck is null)
        {
            writer.WriteNull(name);
            return;
        }

        writer.WriteStartObject(name);
        writer.WriteString("verdict", precheck.Verdict);
        writer.WriteNumber("lines", precheck.Lines);
        writer.WriteNumber("names", precheck.Names);
        writer.WriteNumber("levels", precheck.Levels);
        writer.WriteNumber("expressions", precheck.Expressions);
        writer.WriteNumber("constants", precheck.Constants);
        writer.WriteNumber("theorems", precheck.Theorems);
        writer.WriteNumber("longest_line", precheck.LongestLine);
        writer.WriteNumber("largest_literal_digits", precheck.LargestLiteralDigits);
        writer.WriteNumber("deepest_term", precheck.DeepestTerm);
        writer.WriteBoolean("duplicates_checked", precheck.DuplicatesChecked);
        Text(writer, "duplicates_skipped_reason", precheck.DuplicatesChecked ? null : precheck.DuplicatesSkippedReason);
        TextsOrNull(writer, "axioms_used", precheck.AxiomsUsed);
        writer.WriteEndObject();
    }

    #endregion
}
