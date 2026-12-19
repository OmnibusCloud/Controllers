using System.Security.Cryptography;
using System.Text.Json;
using static OutWit.Controller.AI.Vision.Live.Documents.VisionLiveJson;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// A folder of a run as the tool reads it: the five documents (each read whole but <c>samples.jsonl</c>, read a line at a
/// time), the shards <c>dataset.json</c> names, and <c>run.json</c> when the tool wrote one. A document that is missing or
/// no JSON is read as nothing; the schema check says why.
/// </summary>
internal sealed class VisionLiveRunFolder
{
    #region Fields

    private (int Width, int Height)? m_resolution;

    #endregion

    #region Constructors

    private VisionLiveRunFolder(string folder)
    {
        Folder = folder;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads a folder.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>What it holds.</returns>
    public static VisionLiveRunFolder Load(string folder)
    {
        var run = new VisionLiveRunFolder(folder)
        {
            Dataset = Read(Path.Combine(folder, VisionLiveDocuments.DATASET.File)),
            Report = Read(Path.Combine(folder, VisionLiveDocuments.REPORT.File)),
            Integrity = Read(Path.Combine(folder, VisionLiveDocuments.INTEGRITY.File)),
            Provenance = Read(Path.Combine(folder, VisionLiveDocuments.PROVENANCE.File)),
            Run = Read(Path.Combine(folder, VisionLiveDocuments.RUN_FILE))
        };

        var samples = Path.Combine(folder, VisionLiveDocuments.SAMPLES.File);
        if (File.Exists(samples))
        {
            try
            {
                foreach (var row in Rows(samples))
                {
                    run.SampleRows.Add(row);
                    run.Samples.Add(new VisionLiveSample((int)Number(row, "frame"), Text(row, "status"),
                        At(row, "structural").ValueKind == JsonValueKind.String ? Text(row, "structural") : null,
                        At(row, "shard").ValueKind == JsonValueKind.String ? Text(row, "shard") : null,
                        At(row, "objects").ValueKind == JsonValueKind.Number ? (int)Number(row, "objects") : null,
                        Text(row, "assurance"), At(row, "label_digest").ValueKind == JsonValueKind.String ? Text(row, "label_digest") : ""));
                }
            }
            catch (JsonException)
            {
                run.SamplesUnreadable = true;
            }
        }

        if (run.Dataset is { } dataset && At(dataset, "shards").ValueKind == JsonValueKind.Array)
        {
            foreach (var shard in At(dataset, "shards").EnumerateArray())
            {
                run.Shards.Add(new VisionLiveShard(Text(shard, "name"), (int)Number(shard, "first_frame"), (int)Number(shard, "last_frame"), Number(shard, "images"),
                    Text(shard, "images_file"), Text(shard, "images_sha256"), Number(shard, "images_bytes"), Text(shard, "annotations_file"),
                    Text(shard, "annotations_sha256")));
            }
        }

        return run;
    }

    /// <summary>
    /// The SHA-256 and the size of a file, read once, streamed.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>The SHA-256 in lower-case hex and the bytes.</returns>
    public static (string Sha256, long Bytes) Describe(string path)
    {
        using var stream = File.OpenRead(path);
        return (Convert.ToHexStringLower(SHA256.HashData(stream)), stream.Length);
    }

    /// <summary>
    /// A file of a shard, by the name <c>dataset.json</c> gives it, when it is a plain name in the folder.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The path; null when the name is not a plain file name or the file is not there.</returns>
    public string? FileOf(string name)
    {
        if (name.Length == 0 || name != Path.GetFileName(name) || name.Contains(':') || name.StartsWith('.'))
            return null;

        var path = Path.Combine(Folder, name);
        return File.Exists(path) ? path : null;
    }

    /// <summary>The resolution the provenance names, else the first COCO image's.</summary>
    private (int Width, int Height) ResolutionOf()
    {
        if (Provenance is { } provenance && Number(provenance, "render_options", "resolutionX") > 0)
            return ((int)Number(provenance, "render_options", "resolutionX"), (int)Number(provenance, "render_options", "resolutionY"));

        foreach (var shard in Shards)
        {
            if (FileOf(shard.AnnotationsFile) is { } path && Read(path) is { } coco && At(coco, "images").ValueKind == JsonValueKind.Array
                && At(coco, "images").GetArrayLength() > 0)
            {
                var image = At(coco, "images")[0];
                return ((int)Number(image, "width"), (int)Number(image, "height"));
            }
        }

        return (0, 0);
    }

    #endregion

    #region Properties

    /// <summary>The folder.</summary>
    public string Folder { get; }

    /// <summary><c>dataset.json</c>; null when it is missing or no JSON.</summary>
    public JsonElement? Dataset { get; private init; }

    /// <summary><c>report.json</c>.</summary>
    public JsonElement? Report { get; private init; }

    /// <summary><c>integrity.json</c>.</summary>
    public JsonElement? Integrity { get; private init; }

    /// <summary><c>provenance.json</c>.</summary>
    public JsonElement? Provenance { get; private init; }

    /// <summary><c>run.json</c>, the tool's own record; null when the folder has none.</summary>
    public JsonElement? Run { get; private init; }

    /// <summary>The lines of <c>samples.jsonl</c> as they were read.</summary>
    public List<VisionLiveSample> Samples { get; } = [];

    /// <summary>The lines of <c>samples.jsonl</c> as JSON values, for the model's validator.</summary>
    public List<JsonElement> SampleRows { get; } = [];

    /// <summary>Whether a line of <c>samples.jsonl</c> is not one JSON value.</summary>
    public bool SamplesUnreadable { get; private set; }

    /// <summary>The shards <c>dataset.json</c> names, in its order.</summary>
    public List<VisionLiveShard> Shards { get; } = [];

    /// <summary>
    /// The frames' width: the provenance's Render options', or, for a run that left the resolution to the scene (the
    /// documents say 0), the first image's of the COCO files; 0 when neither says.
    /// </summary>
    public int Width => Resolution.Width;

    /// <summary>The frames' height, as <see cref="Width"/>.</summary>
    public int Height => Resolution.Height;

    /// <summary>The frames' resolution, read once.</summary>
    private (int Width, int Height) Resolution => m_resolution ??= ResolutionOf();

    /// <summary>The first frame of the range, from <c>dataset.json</c>.</summary>
    public int FirstFrame => Dataset is { } dataset ? (int)Number(dataset, "frames", "first") : 0;

    /// <summary>The last frame of the range, from <c>dataset.json</c>.</summary>
    public int LastFrame => Dataset is { } dataset ? (int)Number(dataset, "frames", "last") : 0;

    #endregion
}
