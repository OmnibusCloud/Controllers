using System.Text.Json;

namespace OutWit.Controller.AI.Vision.Live.Expect;

/// <summary>
/// What a kit expects of a run (<c>EXPECTED.json</c>, <c>vision-live-expected/1</c>): runs by name, each a set of
/// expectations that may be left out (and are then not compared). A number is exact or <c>{"min": a, "max": b}</c>. The
/// file is read strictly: a member it does not know is refused, so a misspelt expectation is never passed over.
/// <list type="table">
/// <item><term><c>script</c></term><description>the script the run's folder was made by (its <c>run.json</c>)</description></item>
/// <item><term><c>options</c></term><description>members of the report's options, each exactly</description></item>
/// <item><term><c>images</c>, <c>shards</c></term><description><c>dataset.json</c>'s images and shards</description></item>
/// <item><term><c>by_status</c>, <c>by_assurance</c></term><description>the report's frames, by word</description></item>
/// <item><term><c>without_objects</c></term><description>the report's frames without any object</description></item>
/// <item><term><c>categories</c></term><description>by class name, its <c>instances</c> and <c>frames</c></description></item>
/// <item><term><c>structural</c></term><description>the report's structural failures in all</description></item>
/// <item><term><c>integrity</c></term><description>members of the integrity document's summary: a number or a word</description></item>
/// <item><term><c>alarms</c></term><description>the report's alarms, exactly</description></item>
/// <item><term><c>alarms_include</c>, <c>alarms_exclude</c></term><description>alarms that must, or must not, be raised</description></item>
/// <item><term><c>frames_that_differ</c></term><description><c>{"modulus": m, "remainder": r}</c>: every frame a dispute lists beyond the tolerance (<c>frames_beyond_tolerance</c>, or <c>frames_that_differ</c> for a run of Vision 1.0.0) is r modulo m, and some dispute lists one</description></item>
/// </list>
/// </summary>
internal sealed class VisionLiveExpected
{
    #region Constants

    /// <summary>The form of the file.</summary>
    public const string SCHEMA = "vision-live-expected/1";

    private static readonly string[] TOP = ["schema", "kit", "runs"];

    private static readonly string[] MEMBERS =
    [
        "script", "options", "images", "shards", "by_status", "by_assurance", "without_objects", "categories", "structural", "integrity", "alarms",
        "alarms_include", "alarms_exclude", "frames_that_differ"
    ];

    private static readonly string[] NUMBERS = ["images", "shards", "without_objects", "structural"];

    private static readonly string[] COUNTS = ["by_status", "by_assurance"];

    private static readonly string[] WORD_LISTS = ["alarms", "alarms_include", "alarms_exclude"];

    #endregion

    #region Constructors

    private VisionLiveExpected(string kit, string run, JsonElement expectations)
    {
        Kit = kit;
        Run = run;
        Expectations = expectations;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads one run of a kit's expectations.
    /// </summary>
    /// <param name="json">The file's text.</param>
    /// <param name="run">The run's name.</param>
    /// <param name="error">Why the file is refused; null when it was read.</param>
    /// <returns>The run's expectations; null when the file is refused or has no such run.</returns>
    public static VisionLiveExpected? Parse(string json, string run, out string? error)
    {
        error = null;
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(json);
            root = document.RootElement.Clone();
        }
        catch (JsonException exception)
        {
            error = $"not one JSON value ({exception.Message})";
            return null;
        }

        if (root.ValueKind != JsonValueKind.Object || Unknown(root, TOP) is { } unknown)
        {
            error = $"a member the form does not have at the top{(root.ValueKind == JsonValueKind.Object ? $" ('{Unknown(root, TOP)}')" : "")}";
            return null;
        }

        if (!root.TryGetProperty("schema", out var schema) || schema.ValueKind != JsonValueKind.String || schema.GetString() != SCHEMA)
        {
            error = $"its schema is not {SCHEMA}";
            return null;
        }

        if (!root.TryGetProperty("runs", out var runs) || runs.ValueKind != JsonValueKind.Object)
        {
            error = "it has no runs";
            return null;
        }

        foreach (var each in runs.EnumerateObject())
        {
            if (Problem(each.Value) is { } problem)
            {
                error = $"the run '{each.Name}': {problem}";
                return null;
            }
        }

        if (!runs.TryGetProperty(run, out var expectations))
        {
            error = $"it has no run '{run}' (it has {string.Join(", ", runs.EnumerateObject().Select(each => each.Name))})";
            return null;
        }

        var kit = root.TryGetProperty("kit", out var name) && name.ValueKind == JsonValueKind.String ? name.GetString()! : "";
        return new VisionLiveExpected(kit, run, expectations);
    }

    /// <summary>
    /// Whether a value is a number a kit may expect: a whole number, or <c>{"min": a, "max": b}</c> with a ≤ b.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>True when it is.</returns>
    public static bool IsNumber(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number)
            return value.TryGetInt64(out _);

        return value.ValueKind == JsonValueKind.Object && Unknown(value, ["min", "max"]) == null && value.TryGetProperty("min", out var min) && value.TryGetProperty("max", out var max)
               && min.TryGetInt64(out var low) && max.TryGetInt64(out var high) && low <= high;
    }

    /// <summary>
    /// Whether a number holds to what a kit expects of it.
    /// </summary>
    /// <param name="expected">The expectation: a number or a range.</param>
    /// <param name="value">The number.</param>
    /// <returns>True when it does.</returns>
    public static bool Holds(JsonElement expected, long value)
    {
        if (expected.ValueKind == JsonValueKind.Number)
            return expected.GetInt64() == value;

        return value >= expected.GetProperty("min").GetInt64() && value <= expected.GetProperty("max").GetInt64();
    }

    /// <summary>An expectation as a kit writes it: a number, or <c>a..b</c>.</summary>
    /// <param name="expected">The expectation.</param>
    /// <returns>Its text.</returns>
    public static string Shown(JsonElement expected)
    {
        return expected.ValueKind == JsonValueKind.Number ? expected.GetRawText() : $"{expected.GetProperty("min").GetRawText()}..{expected.GetProperty("max").GetRawText()}";
    }

    #endregion

    #region Tools

    private static string? Problem(JsonElement run)
    {
        if (run.ValueKind != JsonValueKind.Object)
            return "not an object";

        if (Unknown(run, MEMBERS) is { } unknown)
            return $"'{unknown}' is no expectation of the form";

        foreach (var member in run.EnumerateObject())
        {
            var value = member.Value;
            var bad = member.Name switch
            {
                "script" => value.ValueKind != JsonValueKind.String,
                "options" => value.ValueKind != JsonValueKind.Object,
                _ when NUMBERS.Contains(member.Name) => !IsNumber(value),
                _ when COUNTS.Contains(member.Name) => value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Any(count => !IsNumber(count.Value)),
                "categories" => value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Any(category => category.Value.ValueKind != JsonValueKind.Object
                    || Unknown(category.Value, ["instances", "frames"]) != null || category.Value.EnumerateObject().Any(count => !IsNumber(count.Value))),
                "integrity" => value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Any(item => item.Value.ValueKind != JsonValueKind.String && !IsNumber(item.Value)),
                _ when WORD_LISTS.Contains(member.Name) => value.ValueKind != JsonValueKind.Array || value.EnumerateArray().Any(word => word.ValueKind != JsonValueKind.String),
                "frames_that_differ" => value.ValueKind != JsonValueKind.Object || Unknown(value, ["modulus", "remainder"]) != null
                                        || !value.TryGetProperty("modulus", out var modulus) || !modulus.TryGetInt32(out var m) || m < 1
                                        || !value.TryGetProperty("remainder", out var remainder) || !remainder.TryGetInt32(out var r) || r < 0 || r >= m,
                _ => true
            };
            if (bad)
                return $"'{member.Name}' is not of the form's shape";
        }

        return null;
    }

    private static string? Unknown(JsonElement element, string[] known)
    {
        return element.EnumerateObject().Select(member => member.Name).FirstOrDefault(name => !known.Contains(name));
    }

    #endregion

    #region Properties

    /// <summary>The kit's name.</summary>
    public string Kit { get; }

    /// <summary>The run's name.</summary>
    public string Run { get; }

    /// <summary>The run's expectations.</summary>
    public JsonElement Expectations { get; }

    #endregion
}
