using System.Buffers.Binary;
using System.Text;
using OutWit.Controller.AI.Vision.Live.Documents;

namespace OutWit.Controller.AI.Vision.Live.Leaks;

/// <summary>
/// What an images archive says about the machine that made it, read streamed from the file: the archive's comment, each
/// entry's name, time, extra fields, attributes and comment (in the central directory and in its local header), and each
/// PNG's chunks. Render writes every entry at 1980-01-01 00:00 with no extra field and no comment, and keeps only the
/// chunks IHDR, IDAT, IEND, sRGB, gAMA, cHRM and pHYs, none of which can carry a text: anything else is a finding (a time,
/// a text chunk, an extra field that may carry a time or an owner), and every text that is there (a name, a comment, an
/// ancillary chunk's bytes) is held to <see cref="VisionLiveLeaks"/>. Image data is never decoded.
/// </summary>
internal static class VisionLiveArchiveLeaks
{
    #region Constants

    private const ushort DOS_DATE = (0 << 9) | (1 << 5) | 1;

    #endregion

    #region Functions

    /// <summary>
    /// Scans an archive.
    /// </summary>
    /// <param name="path">The archive.</param>
    /// <param name="leaks">The rule of names, ids, paths and times.</param>
    /// <returns>The findings, each with the archive's name and the entry, at most <see cref="VisionLiveLeaks.MAX_FINDINGS"/>; one when the file is no archive.</returns>
    public static IReadOnlyList<string> Find(string path, VisionLiveLeaks leaks)
    {
        var name = Path.GetFileName(path);
        var found = new List<string>();
        using var stream = File.OpenRead(path);
        var archive = VisionLiveZip.Read(stream, out var problem);
        if (archive == null)
            return [$"{name}: cannot be read as an archive ({problem}): nothing of it was looked at"];

        if (archive.Comment.Length > 0)
            found.Add($"{name}: the archive carries a comment{Holding(archive.Comment, leaks)}");

        foreach (var entry in archive.Entries)
        {
            if (found.Count >= VisionLiveLeaks.MAX_FINDINGS)
                break;

            var at = $"{name} {(VisionLiveZip.IsImageName(entry.Name) ? entry.Name : "an entry")}";
            if (!VisionLiveZip.IsImageName(entry.Name))
                found.Add($"{at}: a name that is not Render's{Holding(Encoding.UTF8.GetBytes(entry.Name), leaks)}");
            if (entry.Time != 0 || entry.Date != DOS_DATE || entry.LocalTime != 0 || entry.LocalDate != DOS_DATE)
                found.Add($"{at}: holds {VisionLiveLeaks.TIME} (its time is not the fixed one Render writes)");
            if (entry.Extra.Length > 0 || entry.LocalExtra.Length > 0)
                found.Add($"{at}: carries an extra field (a time or an owner may be in it){Holding(entry.Extra.Concat(entry.LocalExtra).ToArray(), leaks)}");
            if (entry.Comment.Length > 0)
                found.Add($"{at}: carries a comment{Holding(entry.Comment, leaks)}");
            if (entry.Attributes != 0)
                found.Add($"{at}: carries file attributes");

            foreach (var chunk in VisionLiveZip.Chunks(stream, entry))
            {
                if (VisionLiveZip.KEPT_CHUNKS.Contains(chunk.Type))
                    continue;

                var kind = chunk.Type switch
                {
                    "tEXt" or "zTXt" or "iTXt" => "a text chunk",
                    "tIME" => VisionLiveLeaks.TIME,
                    "eXIf" => "an Exif chunk",
                    "iCCP" => "a named colour profile",
                    _ => $"a chunk Render does not keep ({Printable(chunk.Type)})"
                };
                found.Add($"{at}: holds {kind}{Holding(chunk.Data, leaks)}");
            }
        }

        return found.Take(VisionLiveLeaks.MAX_FINDINGS).ToList();
    }

    #endregion

    #region Tools

    private static string Holding(byte[] bytes, VisionLiveLeaks leaks)
    {
        var text = Encoding.Latin1.GetString(bytes);
        return leaks.FindInText(text) is { } kind ? $", and it holds {kind}" : "";
    }

    private static string Printable(string type)
    {
        return type.All(character => character is >= 'A' and <= 'Z' or >= 'a' and <= 'z') ? type : "?";
    }

    #endregion
}
