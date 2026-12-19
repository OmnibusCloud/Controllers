using System.Text.Json;
using OutWit.Controller.AI.Vision.Model.Annotations;
using static OutWit.Controller.AI.Vision.Live.Documents.VisionLiveJson;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// Holds the images archives of a run that are in its folder, read streamed from the files, never decoding an image:
/// every archive by its size and its SHA-256 against <c>dataset.json</c>, and by its headers (the end record, the central
/// directory and every local header: stored entries named <c>images/frame_&lt;frame&gt;.png</c> in frame order, at
/// 1980-01-01 00:00, with no extra field and no comment; every PNG's signature and IHDR: 8-bit RGB, not interlaced, of the
/// run's resolution), holding every image its COCO file lists; and the archives of a sample of shards whole, by the model's
/// archive checker (every entry's CRC-32, every PNG's chunks, the layout from the first byte to the central directory). A
/// shard's archive may hold more images than its COCO file: the frames the host left out keep their image.
/// </summary>
internal sealed class VisionLiveArchives
{
    #region Constants

    private const ushort DOS_DATE = (0 << 9) | (1 << 5) | 1;

    #endregion

    #region Fields

    private readonly VisionLiveRunFolder m_run;

    private readonly List<VisionLiveViolation> m_violations;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the check.
    /// </summary>
    /// <param name="run">The run's folder.</param>
    /// <param name="violations">Where what does not hold goes.</param>
    public VisionLiveArchives(VisionLiveRunFolder run, List<VisionLiveViolation> violations)
    {
        m_run = run;
        m_violations = violations;
    }

    #endregion

    #region Functions

    /// <summary>
    /// The shards whose images are checked whole: every shard when there are at most <paramref name="sample"/>; else the
    /// first, the last and shards evenly between them, <paramref name="sample"/> in all.
    /// </summary>
    /// <param name="shards">The shards.</param>
    /// <param name="sample">How many.</param>
    /// <returns>Their positions, ascending.</returns>
    public static IReadOnlyList<int> Sampled(int shards, int sample)
    {
        if (shards <= sample)
            return [.. Enumerable.Range(0, shards)];

        return [.. Enumerable.Range(0, sample).Select(i => (int)Math.Round((double)i * (shards - 1) / (sample - 1))).Distinct()];
    }

    /// <summary>
    /// Holds the archives in the folder.
    /// </summary>
    /// <param name="sample">How many shards' images are checked whole.</param>
    /// <returns>The archives there, the shards in all, the archives checked whole, and their bytes.</returns>
    public (int Present, int Shards, int Whole, long Bytes) CheckAll(int sample)
    {
        var whole = Sampled(m_run.Shards.Count, sample).ToHashSet();
        var present = 0;
        var checkedWhole = 0;
        long bytes = 0;
        for (var index = 0; index < m_run.Shards.Count; index++)
        {
            var shard = m_run.Shards[index];
            var path = m_run.FileOf(shard.ImagesFile);
            if (path == null)
                continue;

            present++;
            bytes += new FileInfo(path).Length;
            var frames = CocoFrames(shard);
            try
            {
                if (Check(shard, path, frames, whole.Contains(index)))
                    checkedWhole++;
            }
            catch (Exception exception) when (exception is IOException or EndOfStreamException or ArgumentException)
            {
                Add("archive_read", $"{shard.ImagesFile}: cannot be read to its end ({exception.GetType().Name})");
            }
        }

        return (present, m_run.Shards.Count, checkedWhole, bytes);
    }

    #endregion

    #region Tools

    /// <summary>Holds one archive; whether it was checked whole.</summary>
    private bool Check(VisionLiveShard shard, string path, IReadOnlyList<int> coco, bool whole)
    {
        var file = shard.ImagesFile;
        var (sha256, length) = VisionLiveRunFolder.Describe(path);
        if (length != shard.ImagesBytes || sha256 != shard.ImagesSha256)
        {
            Add("archive_sha256", $"{file}: not the archive dataset.json names by size and SHA-256");
            return false;
        }

        using var stream = File.OpenRead(path);
        var archive = VisionLiveZip.Read(stream, out var problem);
        if (archive == null)
        {
            Add("archive_format", $"{file}: {problem}");
            return false;
        }

        var frames = new List<int>();
        var previous = int.MinValue;
        foreach (var entry in archive.Entries)
        {
            if (!VisionLiveZip.TryFrame(entry.Name, out var frame) || frame <= previous)
            {
                Add("archive_entries", $"{file}: an entry not named images/frame_<frame>.png in frame order");
                return false;
            }

            previous = frame;
            frames.Add(frame);
            if (entry.Method != 0 || entry.Flags != 0 || entry.CompressedSize != entry.Size || entry.Time != 0 || entry.Date != DOS_DATE || entry.LocalTime != 0
                || entry.LocalDate != DOS_DATE || entry.Extra.Length > 0 || entry.LocalExtra.Length > 0 || entry.Comment.Length > 0)
            {
                Add("archive_entry", $"{file} {entry.Name}: not stored, at the fixed time Render writes, without extra field or comment");
                return false;
            }

            var header = VisionLiveZip.Header(stream, entry);
            if (header is not { } png || png.Width != m_run.Width || png.Height != m_run.Height || png.Depth != 8 || png.Colour != 2 || png.Interlace != 0)
            {
                Add("archive_png", $"{file} {entry.Name}: not an 8-bit RGB PNG of {m_run.Width}x{m_run.Height}, not interlaced");
                return false;
            }
        }

        if (archive.Comment.Length > 0)
            Add("archive_format", $"{file}: the archive carries a comment");

        var missing = coco.Except(frames).ToList();
        if (missing.Count > 0)
        {
            Add("archive_images", $"{file}: holds no image of {missing.Count} frame(s) its COCO file lists (the first: {missing[0]})");
            return false;
        }

        if (!whole)
            return false;

        var images = archive.Entries.Select(entry => (Frame: VisionLiveZip.TryFrame(entry.Name, out var frame) ? frame : 0,
            Sha256: VisionLabelDigestHex(VisionLiveZip.Data(stream, entry)))).ToList();
        stream.Position = 0;
        var check = VisionImageArchiveChecker.Check(stream, m_run.Width, m_run.Height, images);
        if (!check.Holds)
        {
            Add("archive_whole", $"{file}: {check.Word}{(check.Entry != null ? $" at {check.Entry}" : "")}");
            return false;
        }

        return true;
    }

    /// <summary>The frames a shard's COCO file lists; none when it is not there or no JSON.</summary>
    private IReadOnlyList<int> CocoFrames(VisionLiveShard shard)
    {
        var path = m_run.FileOf(shard.AnnotationsFile);
        if (path == null || Read(path) is not { } coco || At(coco, "images").ValueKind != JsonValueKind.Array)
            return [];

        return [.. At(coco, "images").EnumerateArray().Select(image => (int)Number(image, "id"))];
    }

    private static string VisionLabelDigestHex(byte[] data)
    {
        return VisionLabelDigest.Hex(System.Security.Cryptography.SHA256.HashData(data));
    }

    private void Add(string rule, string detail)
    {
        m_violations.Add(new VisionLiveViolation(rule, detail));
    }

    #endregion
}
