using System.Globalization;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Live.Documents;
using OutWit.Controller.AI.Vision.Live.Leaks;
using OutWit.Controller.AI.Vision.Live.Server;
using static OutWit.Controller.AI.Vision.Live.Documents.VisionLiveJson;

namespace OutWit.Controller.AI.Vision.Live.Commands;

/// <summary>
/// What an ended run of <c>VisionPreview</c> or <c>VisionDataset</c> made, fetched by blob into a folder: the dataset's
/// collection (<c>dataset.json</c> first, then for every shard its archive and its COCO file, named as <c>dataset.json</c>
/// names them), and <c>samples.jsonl</c>, the report, the integrity document and the provenance. The SDK downloads every
/// blob to its file in chunks, resumed after a break; nothing is held in memory but a document being read. Which archives
/// come is the command line's (<c>--images</c>): every one, the sample whose images are checked whole, or none. Nothing a
/// run makes is ever taken as a job's value: the job hands out blob ids only.
/// </summary>
internal sealed class VisionLiveDownload
{
    #region Constants

    private const double MIB = 1024.0 * 1024.0;

    #endregion

    #region Fields

    private readonly VisionLiveSession m_session;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the download.
    /// </summary>
    /// <param name="session">The server, the output and the rule.</param>
    public VisionLiveDownload(VisionLiveSession session)
    {
        m_session = session;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Fetches what a job made.
    /// </summary>
    /// <param name="job">The ended job.</param>
    /// <param name="folder">Where the files go.</param>
    /// <param name="images">Which archives come.</param>
    /// <param name="sample">How many shards' images are checked whole (the archives of <see cref="VisionLiveImages.Sample"/>).</param>
    /// <param name="ct">Stops the downloads.</param>
    /// <returns>The files fetched and their bytes; null when something the run must hand out did not come (said).</returns>
    public async Task<(int Files, long Bytes)?> FetchAsync(IVisionLiveJob job, string folder, VisionLiveImages images, int sample, CancellationToken ct)
    {
        var files = 0;
        long bytes = 0;
        var dataset = await job.ResultAsync<List<Guid?>>(VisionLiveDocuments.DATASET_VARIABLE, ct);
        if (dataset is not { Count: >= 1 } || dataset[0] is not { } datasetBlob || dataset.Skip(1).Any(id => id == null) || dataset.Count % 2 != 1)
        {
            Output.WriteLine($"{VisionLiveGuard.LOUD}{"dataset",-18} DID NOT COME as dataset.json and an archive and a COCO file a shard ({dataset?.Count ?? 0} blob(s))");
            return null;
        }

        foreach (var id in dataset)
            m_session.Leaks.Allow(id!.Value);

        bytes += await DownloadAsync(datasetBlob, Path.Combine(folder, VisionLiveDocuments.DATASET.File), ct);
        files++;
        var shards = Shards(Path.Combine(folder, VisionLiveDocuments.DATASET.File));
        if (shards == null || shards.Count * 2 + 1 != dataset.Count)
        {
            Output.WriteLine($"{VisionLiveGuard.LOUD}{"dataset",-18} dataset.json names {shards?.Count.ToString(CultureInfo.InvariantCulture) ?? "no"} shard(s), the job handed out {(dataset.Count - 1) / 2}");
            return null;
        }

        var wanted = images switch
        {
            VisionLiveImages.All => Enumerable.Range(0, shards.Count).ToHashSet(),
            VisionLiveImages.Sample => VisionLiveArchives.Sampled(shards.Count, sample).ToHashSet(),
            _ => new HashSet<int>()
        };
        Output.WriteLine($"  {"dataset",-18} {shards.Count} shard(s): every COCO file, {wanted.Count} archive(s) ({images.ToString().ToLowerInvariant()})");

        long archiveBytes = 0;
        for (var index = 0; index < shards.Count; index++)
        {
            var (imagesFile, annotationsFile) = shards[index];
            if (!IsPlain(imagesFile) || !IsPlain(annotationsFile))
            {
                Output.WriteLine($"{VisionLiveGuard.LOUD}{"dataset",-18} dataset.json names a shard's file that is not a plain file name: nothing of it is fetched");
                return null;
            }

            bytes += await DownloadAsync(dataset[2 + 2 * index]!.Value, Path.Combine(folder, annotationsFile), ct);
            files++;
            if (!wanted.Contains(index))
                continue;

            var archive = await DownloadAsync(dataset[1 + 2 * index]!.Value, Path.Combine(folder, imagesFile), ct);
            archiveBytes += archive;
            bytes += archive;
            files++;
            Output.WriteLine($"  {imagesFile,-18} {archive / MIB:F1} MiB ({wanted.Count(item => item <= index)} of {wanted.Count}, {archiveBytes / MIB:F1} MiB so far)");
        }

        foreach (var document in VisionLiveDocuments.SINGLE)
        {
            var blob = await job.ResultAsync<Guid?>(document.Variable, ct);
            if (blob == null)
            {
                Output.WriteLine($"{VisionLiveGuard.LOUD}{document.File,-18} DID NOT COME (the job's variable {document.Variable} names no blob)");
                return null;
            }

            m_session.Leaks.Allow(blob.Value);
            bytes += await DownloadAsync(blob.Value, Path.Combine(folder, document.File), ct);
            files++;
        }

        Output.WriteLine($"  {"fetched",-18} {files} file(s), {bytes / MIB:F1} MiB ({archiveBytes / MIB:F1} MiB of archives)");
        return (files, bytes);
    }

    #endregion

    #region Tools

    private async Task<long> DownloadAsync(Guid blob, string path, CancellationToken ct)
    {
        await m_session.Server.DownloadAsync(blob, path, null, ct);
        return new FileInfo(path).Length;
    }

    /// <summary>The files of every shard <c>dataset.json</c> names, in its order; null when it is no JSON.</summary>
    private static List<(string Images, string Annotations)>? Shards(string path)
    {
        if (Read(path) is not { } dataset || At(dataset, "shards").ValueKind != JsonValueKind.Array)
            return null;

        return [.. At(dataset, "shards").EnumerateArray().Select(shard => (Text(shard, "images_file"), Text(shard, "annotations_file")))];
    }

    private static bool IsPlain(string name)
    {
        return name.Length > 0 && name == Path.GetFileName(name) && !name.Contains(':') && !name.StartsWith('.') && name != VisionLiveDocuments.RUN_FILE
               && VisionLiveDocuments.ALL.All(document => document.File != name);
    }

    #endregion

    #region Properties

    private TextWriter Output => m_session.Output;

    #endregion
}
