using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Live.Expect;

/// <summary>
/// What a kit expects of a folder (<c>EXPECTED.json</c>, <c>proof-live-expected/1</c>): of a check
/// run, the word of each item's row (one word, or the words it may be) and what it counts, the rows
/// in all, what every acceptance counts and the alarms; of a replay, the certificate's outcomes and
/// dimensions and the alarms; of a saved preflight, whether a run would start and its refusals.
/// Every member but <c>schema</c> and <c>kind</c> may be left out, and what is left out is not
/// compared. The file is read strictly: a member it does not know is refused, so a misspelt
/// expectation is never passed over.
/// </summary>
internal sealed class ProofLiveExpected
{
    #region Constants

    /// <summary>The form of the file.</summary>
    public const string SCHEMA = "proof-live-expected/1";

    /// <summary>A check run's folder.</summary>
    public const string CHECK = "check";

    /// <summary>A replay's folder.</summary>
    public const string REPLAY = "replay";

    /// <summary>A folder with a check run's saved preflight.</summary>
    public const string PREFLIGHT_CHECK = "preflight-check";

    /// <summary>A folder with a replay's saved preflight.</summary>
    public const string PREFLIGHT_REPLAY = "preflight-replay";

    /// <summary>The members of a certificate a kit may expect, by the name a kit gives them, and their path in the certificate.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> CERTIFICATE_MEMBERS = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["outcome"] = ["outcome"],
        ["execution"] = ["execution"],
        ["assurance"] = ["assurance"],
        ["refusal"] = ["refusal", "code"],
        ["statement_integrity"] = ["dimensions", "statement_integrity", "result"],
        ["axiom_integrity"] = ["dimensions", "axiom_integrity", "result"],
        ["kernel_verification"] = ["dimensions", "kernel_verification", "result"],
        ["execution_integrity"] = ["dimensions", "execution_integrity", "result"],
        ["binding"] = ["dimensions", "execution_integrity", "binding"]
    };

    private static readonly string[] KINDS = [CHECK, REPLAY, PREFLIGHT_CHECK, PREFLIGHT_REPLAY];
    private static readonly HashSet<string> MEMBERS = new(StringComparer.Ordinal) { "schema", "kind", "about", "rows", "items", "accepted_counted", "alarms", "certificate", "preflight" };
    private static readonly HashSet<string> ITEM_MEMBERS = new(StringComparer.Ordinal) { "outcome", "counted" };

    #endregion

    #region Functions

    /// <summary>
    /// Reads a kit's expectations.
    /// </summary>
    /// <param name="json">The file's text.</param>
    /// <param name="error">What is wrong with it; null when it was read.</param>
    /// <returns>The expectations; null when the file is refused.</returns>
    public static ProofLiveExpected? Parse(string json, out string? error)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            error = Refused(root);
            return error == null ? Read(root) : null;
        }
        catch (JsonException)
        {
            error = "it is not one JSON value";
            return null;
        }
    }

    #endregion

    #region Tools

    /// <summary>What makes a file no kit's expectations; null when nothing does.</summary>
    private static string? Refused(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            return "it is not a JSON object";

        if (!root.TryGetProperty("schema", out var schema) || schema.ValueKind != JsonValueKind.String || schema.GetString() != SCHEMA)
            return $"its schema is not {SCHEMA}";

        if (!root.TryGetProperty("kind", out var kind) || kind.ValueKind != JsonValueKind.String || !KINDS.Contains(kind.GetString()))
            return $"its kind is none of {string.Join(", ", KINDS)}";

        if (root.EnumerateObject().Select(member => member.Name).FirstOrDefault(name => !MEMBERS.Contains(name)) is { } unknown)
            return $"'{Shown(unknown)}' is no member of it";

        if (root.TryGetProperty("rows", out var rows) && (rows.ValueKind != JsonValueKind.Number || !rows.TryGetInt32(out var count) || count < 0))
            return "rows is not a whole number";

        if (root.TryGetProperty("items", out var items))
        {
            if (items.ValueKind != JsonValueKind.Object)
                return "items is not an object";

            foreach (var item in items.EnumerateObject())
            {
                if (Words(item.Value) == null && (item.Value.ValueKind != JsonValueKind.Object || item.Value.EnumerateObject().Any(member => !ITEM_MEMBERS.Contains(member.Name) || Words(member.Value) == null)))
                    return $"the item '{Shown(item.Name)}' is neither a word, a list of words nor an object of outcome and counted";
            }
        }

        if (root.TryGetProperty("accepted_counted", out var word) && word.ValueKind != JsonValueKind.String)
            return "accepted_counted is not a word";

        if (root.TryGetProperty("alarms", out var alarms) && Words(alarms) == null)
            return "alarms is not a list of words";

        if (root.TryGetProperty("certificate", out var certificate)
            && (certificate.ValueKind != JsonValueKind.Object
                || certificate.EnumerateObject().Any(member => !CERTIFICATE_MEMBERS.ContainsKey(member.Name) || member.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))))
            return $"certificate is not an object of words, each one of {string.Join(", ", CERTIFICATE_MEMBERS.Keys)}";

        if (root.TryGetProperty("preflight", out var preflight) && !IsPreflight(preflight))
            return "preflight is not an object of runnable (true or false), refusals (an object of codes by item id), challenge_refusals (a list of codes) " +
                   "and option_problems (a whole number)";

        return null;
    }

    /// <summary>Whether a preflight's expectations have their shapes.</summary>
    private static bool IsPreflight(JsonElement preflight)
    {
        if (preflight.ValueKind != JsonValueKind.Object)
            return false;

        foreach (var member in preflight.EnumerateObject())
        {
            var held = member.Name switch
            {
                "runnable" => member.Value.ValueKind is JsonValueKind.True or JsonValueKind.False,
                "refusals" => member.Value.ValueKind == JsonValueKind.Object && member.Value.EnumerateObject().All(refusal => refusal.Value.ValueKind == JsonValueKind.String),
                "challenge_refusals" => member.Value.ValueKind == JsonValueKind.Array && Words(member.Value) != null,
                "option_problems" => member.Value.ValueKind == JsonValueKind.Number && member.Value.TryGetInt32(out var count) && count >= 0,
                _ => false
            };
            if (!held)
                return false;
        }

        return true;
    }

    private static ProofLiveExpected Read(JsonElement root)
    {
        var expected = new ProofLiveExpected { Kind = root.GetProperty("kind").GetString()! };
        if (root.TryGetProperty("rows", out var rows))
            expected.Rows = rows.GetInt32();

        if (root.TryGetProperty("items", out var items))
        {
            expected.Items = new Dictionary<string, (IReadOnlyList<string>? Outcome, IReadOnlyList<string>? Counted)>(StringComparer.Ordinal);
            foreach (var item in items.EnumerateObject())
            {
                expected.Items[item.Name] = item.Value.ValueKind == JsonValueKind.Object
                    ? (item.Value.TryGetProperty("outcome", out var outcome) ? Words(outcome) : null, item.Value.TryGetProperty("counted", out var counted) ? Words(counted) : null)
                    : (Words(item.Value), null);
            }
        }

        if (root.TryGetProperty("accepted_counted", out var accepted))
            expected.AcceptedCounted = accepted.GetString();

        if (root.TryGetProperty("alarms", out var alarms))
            expected.Alarms = Words(alarms);

        if (root.TryGetProperty("certificate", out var certificate))
            expected.Certificate = certificate.EnumerateObject().ToDictionary(member => member.Name, member => member.Value.ValueKind == JsonValueKind.Null ? null : member.Value.GetString(), StringComparer.Ordinal);

        if (root.TryGetProperty("preflight", out var preflight))
            expected.Preflight = preflight.Clone();

        return expected;
    }

    /// <summary>A word or a list of words; null when it is neither.</summary>
    private static IReadOnlyList<string>? Words(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => [value.GetString()!],
            JsonValueKind.Array when value.EnumerateArray().All(item => item.ValueKind == JsonValueKind.String) => [.. value.EnumerateArray().Select(item => item.GetString()!)],
            _ => null
        };
    }

    private static string Shown(string text)
    {
        return text.Length <= 64 ? text : text[..64];
    }

    #endregion

    #region Properties

    /// <summary>What the folder holds: <see cref="CHECK"/>, <see cref="REPLAY"/>, <see cref="PREFLIGHT_CHECK"/> or <see cref="PREFLIGHT_REPLAY"/>.</summary>
    public string Kind { get; private init; } = "";

    /// <summary>The rows of the results in all; null when not expected.</summary>
    public int? Rows { get; private set; }

    /// <summary>By item id, the words its row may come to and what it may count; null when no item is expected.</summary>
    public Dictionary<string, (IReadOnlyList<string>? Outcome, IReadOnlyList<string>? Counted)>? Items { get; private set; }

    /// <summary>What every accepted row counts (<c>verified</c>, <c>unverified</c>); null when not expected.</summary>
    public string? AcceptedCounted { get; private set; }

    /// <summary>The alarms of the integrity document, exactly; null when not expected.</summary>
    public IReadOnlyList<string>? Alarms { get; private set; }

    /// <summary>The certificate's members a kit expects, by their names in <see cref="CERTIFICATE_MEMBERS"/>; a null value expects null.</summary>
    public Dictionary<string, string?>? Certificate { get; private set; }

    /// <summary>What a saved preflight must say; an undefined element when nothing is expected of it.</summary>
    public JsonElement Preflight { get; private set; }

    #endregion
}
