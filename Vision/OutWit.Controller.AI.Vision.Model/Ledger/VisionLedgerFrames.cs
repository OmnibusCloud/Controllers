using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model.Ledger;

/// <summary>
/// The frames of a settled chunk as the ledger keeps them, from the settled answer's rows and the
/// manifest: a row Render did not write as <c>ok</c> fails with its own word; an <c>ok</c> row
/// with a non-zero <c>pass_index</c> the manifest does not map fails with <c>index_unmapped</c>; every
/// other row is in the dataset. The structural checks are deterministic, so honest copies fail them the
/// same way: a failure is no lie.
/// </summary>
public static class VisionLedgerFrames
{
    #region Functions

    /// <summary>
    /// The structural check a row fails on the host.
    /// </summary>
    /// <param name="row">The row, taken by <see cref="VisionAnnotationsReader"/>.</param>
    /// <param name="manifest">The manifest.</param>
    /// <returns>One of <see cref="VisionRunWords.STRUCTURAL_WORDS"/>; null when the frame is in the dataset.</returns>
    public static string? StructuralOf(VisionAnnotationRow row, VisionManifestData manifest)
    {
        return StructuralOf(row, manifest.CategoryMap());
    }

    /// <summary>
    /// The ledger's frames of a settled chunk.
    /// </summary>
    /// <param name="rows">The settled answer's rows, in frame order.</param>
    /// <param name="manifest">The manifest.</param>
    /// <returns>The frames, in frame order.</returns>
    public static List<VisionLedgerFrameData> Settled(IEnumerable<VisionAnnotationRow> rows, VisionManifestData manifest)
    {
        var frames = new List<VisionLedgerFrameData>();
        var categories = manifest.CategoryMap();
        foreach (var row in rows)
        {
            var structural = StructuralOf(row, categories);
            frames.Add(new VisionLedgerFrameData
            {
                Frame = row.Frame,
                Status = structural == null ? VisionRunWords.OK : VisionRunWords.STRUCTURAL,
                Structural = structural ?? "",
                LabelDigest = row.LabelDigest,
                Objects = structural == null ? [.. row.Objects.Select(item => new VisionLedgerObjectData { PassIndex = item.PassIndex, Pixels = item.Pixels })] : []
            });
        }

        return frames;
    }

    /// <summary>
    /// The ledger's frames of a chunk that did not settle: a dispute that stands, or no answer.
    /// </summary>
    /// <param name="frames">The chunk's frames, ascending.</param>
    /// <param name="status"><see cref="VisionRunWords.DISPUTED"/> or <see cref="VisionRunWords.NO_RESULT"/>.</param>
    /// <returns>The frames, in frame order.</returns>
    public static List<VisionLedgerFrameData> Unsettled(IEnumerable<int> frames, string status)
    {
        return [.. frames.Select(frame => new VisionLedgerFrameData { Frame = frame, Status = status })];
    }

    #endregion

    #region Tools

    private static string? StructuralOf(VisionAnnotationRow row, IReadOnlyDictionary<int, int> categories)
    {
        if (row.Status != RenderAnnotationStatus.OK)
            return row.Status;

        return row.Objects.Any(item => !categories.ContainsKey(item.PassIndex)) ? VisionRunWords.INDEX_UNMAPPED : null;
    }

    #endregion
}
