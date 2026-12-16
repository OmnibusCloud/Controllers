using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// The report of the controller's own Lean module about one item (<c>#wit_proof_report</c>): one
/// JSON object of the form <c>witproof-report/1</c>, the text of one information message. The
/// form is closed: every member below, each once, nothing else; a text of any other shape is no
/// report. What it says is read as it is: whether it is the report of this run (its place, its
/// nonce, that it is the only one) is the classifier's to decide.
/// </summary>
internal sealed class ProofLeanReport
{
    #region Constants

    /// <summary>The form of the report, as the module writes it.</summary>
    public const string FORMAT = "witproof-report/1";

    /// <summary>The kind of a theorem.</summary>
    public const string KIND_THEOREM = "theorem";

    /// <summary>The kind of a definition.</summary>
    public const string KIND_DEFINITION = "definition";

    /// <summary>The kind of a constant that is not there.</summary>
    public const string KIND_MISSING = "missing";

    /// <summary>The most axioms a report may name.</summary>
    public const int AXIOM_CAP = 1024;

    /// <summary>The longest name or word a report may hold, in characters.</summary>
    public const int NAME_CAP = 1024;

    private const int DEPTH = 8;

    private static readonly HashSet<string> MEMBERS =
    [
        "format", "nonce", "lean", "name", "kind", "challenge_kind", "same_type", "axioms", "native_axioms",
        "type_hash", "value_hash", "challenge_type_hash", "challenge", "solution"
    ];

    private static readonly HashSet<string> KINDS = ["theorem", "definition", "axiom", "opaque", "other", "missing"];

    private static readonly JsonDocumentOptions OPTIONS = new() { MaxDepth = DEPTH };

    #endregion

    #region Functions

    /// <summary>
    /// Reads a report.
    /// </summary>
    /// <param name="text">The text of the message.</param>
    /// <returns>The report; null when the text is not one of the form.</returns>
    public static ProofLeanReport? Parse(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text, OPTIONS);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var member in root.EnumerateObject())
            {
                if (!MEMBERS.Contains(member.Name) || !seen.Add(member.Name))
                    return null;
            }

            if (seen.Count != MEMBERS.Count || Word(root, "format") != FORMAT)
                return null;

            var kind = Word(root, "kind");
            var challengeKind = Word(root, "challenge_kind");
            var axioms = Names(root, "axioms");
            var native = Names(root, "native_axioms");
            var sameType = root.GetProperty("same_type");
            if (kind == null || !KINDS.Contains(kind) || challengeKind == null || !KINDS.Contains(challengeKind)
                || axioms == null || native == null || native.Except(axioms, StringComparer.Ordinal).Any()
                || sameType.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
                || Word(root, "nonce") is not { } nonce || Word(root, "lean") is not { } lean || Word(root, "name") is not { } name
                || Hash(root, "type_hash") is not { } typeHash || Hash(root, "value_hash") is not { } valueHash
                || Hash(root, "challenge_type_hash") is not { } challengeTypeHash
                || !Cost(root, "challenge", out var challenge) || !Cost(root, "solution", out var solution))
                return null;

            return new ProofLeanReport
            {
                Nonce = nonce,
                Lean = lean,
                Name = name,
                Kind = kind,
                ChallengeKind = challengeKind,
                SameType = sameType.ValueKind == JsonValueKind.True,
                Axioms = axioms,
                NativeAxioms = native,
                TypeHash = typeHash,
                ValueHash = valueHash,
                ChallengeTypeHash = challengeTypeHash,
                ChallengeHeartbeats = challenge?.Heartbeats,
                ChallengeNanos = challenge?.Nanos,
                SolutionHeartbeats = solution?.Heartbeats,
                SolutionNanos = solution?.Nanos
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    #endregion

    #region Tools

    private static string? Word(JsonElement root, string member)
    {
        var value = root.GetProperty(member);
        return value.ValueKind == JsonValueKind.String && value.GetString() is { Length: <= NAME_CAP } text ? text : null;
    }

    private static List<string>? Names(JsonElement root, string member)
    {
        var value = root.GetProperty(member);
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() > AXIOM_CAP)
            return null;

        var names = new List<string>();
        foreach (var entry in value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String || entry.GetString() is not { Length: > 0 and <= NAME_CAP } name)
                return null;

            names.Add(name);
        }

        return names;
    }

    private static ulong? Hash(JsonElement root, string member)
    {
        var value = root.GetProperty(member);
        return value.ValueKind == JsonValueKind.Number && value.TryGetUInt64(out var hash) ? hash : null;
    }

    /// <summary>A measured part's cost: null, or exactly <c>{"heartbeats": n, "nanos": n}</c>.</summary>
    private static bool Cost(JsonElement root, string member, out (long Heartbeats, long Nanos)? cost)
    {
        cost = null;
        var value = root.GetProperty(member);
        if (value.ValueKind == JsonValueKind.Null)
            return true;

        if (value.ValueKind != JsonValueKind.Object)
            return false;

        long heartbeats = -1, nanos = -1;
        var members = 0;
        foreach (var field in value.EnumerateObject())
        {
            members++;
            if (field.Value.ValueKind != JsonValueKind.Number)
                return false;

            if (field.Name == "heartbeats" && heartbeats < 0 && field.Value.TryGetInt64(out var count) && count >= 0)
                heartbeats = count;
            else if (field.Name == "nanos" && nanos < 0 && field.Value.TryGetInt64(out var time) && time >= 0)
                nanos = time;
            else
                return false;
        }

        if (members != 2 || heartbeats < 0 || nanos < 0)
            return false;

        cost = (heartbeats, nanos);
        return true;
    }

    #endregion

    #region Properties

    /// <summary>The nonce the process was given, as the module read it from its environment.</summary>
    public required string Nonce { get; init; }

    /// <summary>Lean's version, as the module's toolchain states it.</summary>
    public required string Lean { get; init; }

    /// <summary>The solution's constant, by its full name.</summary>
    public required string Name { get; init; }

    /// <summary>The kind of the solution's constant: <c>theorem</c>, <c>definition</c>, <c>axiom</c>, <c>opaque</c>, <c>other</c>, or <c>missing</c>.</summary>
    public required string Kind { get; init; }

    /// <summary>The kind of the challenge's constant, in the same words.</summary>
    public required string ChallengeKind { get; init; }

    /// <summary>Whether the solution's type and universe parameters are the challenge's.</summary>
    public required bool SameType { get; init; }

    /// <summary>The axioms the solution rests on.</summary>
    public required IReadOnlyList<string> Axioms { get; init; }

    /// <summary>Those of the axioms that stand for a native evaluation.</summary>
    public required IReadOnlyList<string> NativeAxioms { get; init; }

    /// <summary>The hash of the solution's type (Lean's structural hash); 0 when there is no constant.</summary>
    public required ulong TypeHash { get; init; }

    /// <summary>The hash of the solution's value; 0 when it has none.</summary>
    public required ulong ValueHash { get; init; }

    /// <summary>The hash of the challenge's type; 0 when there is no constant.</summary>
    public required ulong ChallengeTypeHash { get; init; }

    /// <summary>The heartbeats the challenge's command took; null when it was not measured.</summary>
    public long? ChallengeHeartbeats { get; init; }

    /// <summary>The nanoseconds the challenge's command took; null when it was not measured.</summary>
    public long? ChallengeNanos { get; init; }

    /// <summary>The heartbeats the solution's command took; null when it was not measured.</summary>
    public long? SolutionHeartbeats { get; init; }

    /// <summary>The nanoseconds the solution's command took; null when it was not measured.</summary>
    public long? SolutionNanos { get; init; }

    #endregion
}
