using System.Globalization;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Live.Leaks;
using OutWit.Controller.AI.Vision.Model;
using static OutWit.Controller.AI.Vision.Live.Documents.VisionLiveJson;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// The summary of a run, from its documents: the frames by status and by assurance, the classes, the shards, the copies,
/// disputes, lies, repairs, refusals and faults, the binding and the sampling, the versions, the alarms; then what the
/// run shows of the controller's acceptance: every frame accounted for, the shards within 256 MiB, the COCO files in
/// pycocotools, nothing of a machine in a document or an archive, and lies caught and settled by disputes. A line that
/// starts with <c>!!!</c> is one a lab must not miss.
/// </summary>
internal sealed class VisionLiveSummary
{
    #region Fields

    private readonly TextWriter m_output;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the summary.
    /// </summary>
    /// <param name="output">Where the lines go.</param>
    public VisionLiveSummary(TextWriter output)
    {
        m_output = output;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Prints the summary of a folder that was held.
    /// </summary>
    /// <param name="run">The folder as read.</param>
    /// <param name="verdict">What holding it came to.</param>
    /// <returns>The alarms of the report.</returns>
    public IReadOnlyList<string> Print(VisionLiveRunFolder run, VisionLiveFolderVerdict verdict)
    {
        var report = run.Report ?? default;
        var summary = run.Integrity is { } integrity ? At(integrity, "summary") : default;
        var provenance = run.Provenance ?? default;

        m_output.WriteLine($"frames   : {run.FirstFrame}..{run.LastFrame}, {run.Samples.Count} in samples.jsonl; {Counts(report, "frames", "by_status")}");
        m_output.WriteLine($"assurance: {Counts(report, "frames", "by_assurance")}; without objects {Text(report, "frames", "without_objects")}");
        if (At(report, "categories").ValueKind == JsonValueKind.Array)
        {
            var classes = At(report, "categories").EnumerateArray()
                .Select(category => $"{Text(category, "name")} {Text(category, "instances")} in {Text(category, "frames")} frame(s)");
            m_output.WriteLine($"classes  : {string.Join("; ", classes)}");
        }

        var bytes = run.Shards.Select(shard => shard.ImagesBytes).ToList();
        m_output.WriteLine(bytes.Count == 0
            ? "shards   : none"
            : $"shards   : {bytes.Count}, archives {Mib(bytes.Min())}..{Mib(bytes.Max())} MiB, {Mib(bytes.Sum())} MiB in all");
        m_output.WriteLine($"copies   : chunks {Text(summary, "chunks")}, copies made {Text(summary, "copies_made")}, compared {Text(summary, "compared")} (agreements {Text(summary, "agreements")}, "
                           + $"within the tolerance {Text(summary, "agreements_within_tolerance")}), disagreements {Text(summary, "disagreements")}, one copy {Text(summary, "one_copy")}");
        m_output.WriteLine($"disputes : {Text(summary, "disputes")} ({Counts(summary, "dispute_causes")}), outcomes {Counts(summary, "dispute_outcomes")}");
        m_output.WriteLine($"{(Number(summary, "lies") > 0 ? VisionLiveGuard.LOUD : "")}lies     : {Text(summary, "lies")} in {Text(summary, "chunks_with_lies")} chunk(s)");
        m_output.WriteLine($"repairs  : {Text(summary, "repairs")} ({Counts(summary, "repairs_by_reason")}); refused {Text(summary, "rejected_results")} ({Nonzero(summary, "rejected")}); "
                           + $"faults {Text(summary, "node_faults")} ({Nonzero(summary, "node_faults_by_code")}); no result {Text(summary, "no_result")}");
        m_output.WriteLine($"binding  : {Text(summary, "binding")} (bound {Text(summary, "results_bound")}, unbound {Text(summary, "results_unbound")}); "
                           + $"sampling {Text(summary, "sampling")} at {Text(summary, "sampling_rate")}");
        m_output.WriteLine($"versions : vision {Text(provenance, "versions", "vision")}, render {Text(provenance, "versions", "render")}, grid {Text(provenance, "versions", "grid")}; "
                           + $"{string.Join(", ", Strings(provenance, "blender", "versions"))} ({Text(provenance, "blender", "asset_release")}); {string.Join(", ", Strings(provenance, "readers"))}");

        var alarms = Strings(report, "alarms");
        m_output.WriteLine(alarms.Count == 0 ? "alarms   : none" : $"{VisionLiveGuard.LOUD}alarms   : {string.Join(", ", alarms)}");
        Acceptance(run, verdict, summary);
        return alarms;
    }

    #endregion

    #region Tools

    private void Acceptance(VisionLiveRunFolder run, VisionLiveFolderVerdict verdict, JsonElement summary)
    {
        var accounted = run.Samples.Count == Math.Max(0, run.LastFrame - run.FirstFrame + 1) && !verdict.Violations.Any(violation => violation.Rule is "samples_range" or "samples_word");
        Line("every frame ok or listed with its word", accounted);
        Line("every shard within 256 MiB", run.Shards.All(shard => shard.ImagesBytes <= VisionLiveConsistency.MAX_SHARD_BYTES));
        if (verdict.PythonRan)
            Line("the COCO files load in pycocotools", verdict.PythonFailures.Count == 0);
        else
            m_output.WriteLine("  accept : the COCO files in pycocotools: not run (--python)");

        Line($"nothing of a machine in a document{(verdict.Archives.Present > 0 ? " or an archive" : "")}", verdict.Leaks.Count == 0);
        var lies = Number(summary, "lies");
        if (lies > 0)
        {
            var resolved = Number(summary, "disputes_resolved");
            var standing = Number(summary, "disputed");
            Line($"lies caught ({lies}) and settled by disputes ({resolved} resolved, {standing} standing)", resolved > 0 && standing == 0);
        }
        else
        {
            m_output.WriteLine("  accept : no lie was counted");
        }
    }

    private void Line(string what, bool held)
    {
        m_output.WriteLine(held ? $"  accept : {what}: held" : $"{VisionLiveGuard.LOUD}accept : {what}: NOT HELD");
    }

    private static string Nonzero(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        if (value.ValueKind != JsonValueKind.Object)
            return UNKNOWN;

        var counts = value.EnumerateObject().Where(member => member.Value.ValueKind == JsonValueKind.Number && member.Value.GetInt64() > 0)
            .Select(member => $"{member.Name} {member.Value.GetInt64()}").ToList();
        return counts.Count == 0 ? "-" : string.Join(", ", counts);
    }

    private static string Mib(long bytes)
    {
        return (bytes / 1048576.0).ToString("F1", CultureInfo.InvariantCulture);
    }

    #endregion
}
