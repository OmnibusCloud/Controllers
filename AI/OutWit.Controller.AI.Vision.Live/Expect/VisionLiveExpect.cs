using System.Text.Json;
using OutWit.Controller.AI.Vision.Live.Documents;
using static OutWit.Controller.AI.Vision.Live.Documents.VisionLiveJson;

namespace OutWit.Controller.AI.Vision.Live.Expect;

/// <summary>
/// Holds a run's documents to what a kit expects of them (<see cref="VisionLiveExpected"/>): every expectation the run
/// states is compared, and every difference is said with its place, never a value of a machine.
/// </summary>
internal static class VisionLiveExpect
{
    #region Functions

    /// <summary>
    /// Compares a run with a kit's expectations.
    /// </summary>
    /// <param name="run">The run's folder.</param>
    /// <param name="expected">The expectations.</param>
    /// <returns>The differences; none when the run is as the kit expects.</returns>
    public static IReadOnlyList<string> Compare(VisionLiveRunFolder run, VisionLiveExpected expected)
    {
        var differences = new List<string>();
        var want = expected.Expectations;
        var dataset = run.Dataset ?? default;
        var report = run.Report ?? default;
        var summary = run.Integrity is { } integrity ? At(integrity, "summary") : default;

        if (want.TryGetProperty("script", out var script) && run.Run is { } record && Text(record, "script") != script.GetString())
            differences.Add($"the script: the kit expects {script.GetString()}, the folder was made by {Text(record, "script")}");

        if (want.TryGetProperty("options", out var options))
        {
            foreach (var option in options.EnumerateObject())
            {
                var value = At(report, "options", option.Name);
                if (value.ValueKind == JsonValueKind.Undefined || !Same(option.Value, value))
                    differences.Add($"the option {option.Name}: the kit expects {option.Value.GetRawText()}, the report says {Text(report, "options", option.Name)}");
            }
        }

        CompareNumber(differences, want, "images", "dataset.json's images", Number(dataset, "images"));
        CompareNumber(differences, want, "shards", "the shards", run.Shards.Count);
        CompareNumber(differences, want, "without_objects", "the frames without objects", Number(report, "frames", "without_objects"));
        if (want.TryGetProperty("structural", out var structural))
        {
            var failures = At(report, "structural_by_word").ValueKind == JsonValueKind.Object ? At(report, "structural_by_word").EnumerateObject().Sum(word => word.Value.GetInt64()) : 0;
            if (!VisionLiveExpected.Holds(structural, failures))
                differences.Add($"the structural failures: the kit expects {VisionLiveExpected.Shown(structural)}, the report counts {failures}");
        }

        Counts(differences, want, "by_status", "frames by status", At(report, "frames", "by_status"));
        Counts(differences, want, "by_assurance", "frames by assurance", At(report, "frames", "by_assurance"));

        if (want.TryGetProperty("categories", out var categories))
        {
            var stated = At(report, "categories").ValueKind == JsonValueKind.Array ? At(report, "categories").EnumerateArray().ToList() : [];
            foreach (var category in categories.EnumerateObject())
            {
                var found = stated.FirstOrDefault(item => Text(item, "name") == category.Name);
                if (found.ValueKind == JsonValueKind.Undefined)
                {
                    differences.Add($"the class {category.Name}: not in the report");
                    continue;
                }

                foreach (var count in category.Value.EnumerateObject())
                {
                    if (!VisionLiveExpected.Holds(count.Value, Number(found, count.Name)))
                        differences.Add($"the class {category.Name}: {count.Name} {Number(found, count.Name)}, where the kit expects {VisionLiveExpected.Shown(count.Value)}");
                }
            }
        }

        if (want.TryGetProperty("integrity", out var expectedSummary))
        {
            foreach (var item in expectedSummary.EnumerateObject())
            {
                var value = At(summary, item.Name);
                if (item.Value.ValueKind == JsonValueKind.String)
                {
                    if (Text(summary, item.Name) != item.Value.GetString())
                        differences.Add($"integrity's {item.Name}: {Text(summary, item.Name)}, where the kit expects {item.Value.GetString()}");
                }
                else if (value.ValueKind != JsonValueKind.Number || !VisionLiveExpected.Holds(item.Value, Number(summary, item.Name)))
                {
                    differences.Add($"integrity's {item.Name}: {Text(summary, item.Name)}, where the kit expects {VisionLiveExpected.Shown(item.Value)}");
                }
            }
        }

        var alarms = Strings(report, "alarms");
        if (want.TryGetProperty("alarms", out var exact))
        {
            var wanted = exact.EnumerateArray().Select(word => word.GetString()!).ToList();
            if (!wanted.Order(StringComparer.Ordinal).SequenceEqual(alarms.Order(StringComparer.Ordinal), StringComparer.Ordinal))
                differences.Add($"the alarms: [{string.Join(", ", alarms)}], where the kit expects [{string.Join(", ", wanted)}]");
        }

        if (want.TryGetProperty("alarms_include", out var include))
        {
            foreach (var word in include.EnumerateArray().Select(word => word.GetString()!).Where(word => !alarms.Contains(word)))
                differences.Add($"the alarm {word} is not raised, where the kit expects it");
        }

        if (want.TryGetProperty("alarms_exclude", out var exclude))
        {
            foreach (var word in exclude.EnumerateArray().Select(word => word.GetString()!).Where(alarms.Contains))
                differences.Add($"the alarm {word} is raised, where the kit expects it not to be");
        }

        if (want.TryGetProperty("frames_that_differ", out var modular))
            FramesThatDiffer(differences, run, modular.GetProperty("modulus").GetInt32(), modular.GetProperty("remainder").GetInt32());

        return differences;
    }

    #endregion

    #region Tools

    private static void CompareNumber(List<string> differences, JsonElement want, string name, string what, long value)
    {
        if (want.TryGetProperty(name, out var expected) && !VisionLiveExpected.Holds(expected, value))
            differences.Add($"{what}: {value}, where the kit expects {VisionLiveExpected.Shown(expected)}");
    }

    private static void Counts(List<string> differences, JsonElement want, string name, string what, JsonElement counts)
    {
        if (!want.TryGetProperty(name, out var expected))
            return;

        foreach (var count in expected.EnumerateObject())
        {
            if (!VisionLiveExpected.Holds(count.Value, Number(counts, count.Name)))
                differences.Add($"{what}: {count.Name} {Number(counts, count.Name)}, where the kit expects {VisionLiveExpected.Shown(count.Value)}");
        }
    }

    /// <summary>
    /// Holds the frames a lie is in to a kit's rule: each dispute's <c>frames_beyond_tolerance</c>, which leave out the
    /// honest one-pixel differences of two platforms (a run of Vision 1.0.0 has only <c>frames_that_differ</c>, and
    /// those are read instead).
    /// </summary>
    private static void FramesThatDiffer(List<string> differences, VisionLiveRunFolder run, int modulus, int remainder)
    {
        var integrity = run.Integrity ?? default;
        var listed = At(integrity, "disputes").ValueKind == JsonValueKind.Array
            ? At(integrity, "disputes").EnumerateArray().SelectMany(dispute => Frames(dispute)).ToList()
            : new List<long>();
        if (listed.Count == 0)
        {
            differences.Add($"no dispute lists a frame beyond the tolerance, where the kit expects frames {remainder} modulo {modulus}");
            return;
        }

        var other = listed.Where(frame => frame % modulus != remainder).ToList();
        if (other.Count > 0)
            differences.Add($"the disputes list {other.Count} frame(s) beyond the tolerance that are not {remainder} modulo {modulus} (the first: {other[0]})");
    }

    private static IEnumerable<long> Frames(JsonElement dispute)
    {
        var frames = At(dispute, "frames_beyond_tolerance").ValueKind == JsonValueKind.Array ? At(dispute, "frames_beyond_tolerance") : At(dispute, "frames_that_differ");
        return frames.ValueKind == JsonValueKind.Array ? frames.EnumerateArray().Select(frame => frame.GetInt64()) : [];
    }

    private static bool Same(JsonElement expected, JsonElement value)
    {
        if (expected.ValueKind == JsonValueKind.Number && value.ValueKind == JsonValueKind.Number)
            return expected.GetDouble() == value.GetDouble();

        return expected.ValueKind == value.ValueKind && expected.GetRawText() == value.GetRawText();
    }

    #endregion
}
