using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Settlement;

/// <summary>
/// Answers of a chunk for the settlement's rules, in memory: their rows (frames 1 to 4 of the rig, 64 by 64) and their
/// archives' digests, with no blob behind them. Frame 1 has rectangles whose corners make copies a pixel or more apart:
/// <see cref="A"/> as rendered, <see cref="B"/> three corners off (within the tolerance of A), <see cref="C"/> two
/// corners more (within the tolerance of B, not of A: the agreement is not transitive), <see cref="D"/> another corner
/// off (within the tolerance of A and of B), and <see cref="SHIFTED"/> an object moved a pixel (a lie).
/// </summary>
internal static class VisionSettleCases
{
    #region Constants

    public const string A = "a";

    public const string B = "b";

    public const string C = "c";

    public const string D = "d";

    public const string SHIFTED = "shifted";

    /// <summary>Frame 1 as <see cref="B"/> (within the tolerance of <see cref="A"/>), and frame 3's object of pass index 1 moved one pixel (beyond it).</summary>
    public const string NOISY_SHIFTED = "noisy_shifted";

    /// <summary>The chunk's frames.</summary>
    public static readonly IReadOnlyList<int> FRAMES = [1, 2, 3, 4];

    // The corners of frame 1's rectangles: pass 1 at (5, 4), 8 by 6; pass 2 at (40, 9), 6 by 10; pass 3 at (11, 40), 12 by 8.
    private static readonly (int X, int Y)[] OFF_IN_B = [(5, 4), (40, 9), (11, 40)];

    private static readonly (int X, int Y)[] OFF_IN_C = [(5, 4), (40, 9), (11, 40), (12, 4), (45, 9)];

    private static readonly (int X, int Y)[] OFF_IN_D = [(22, 47)];

    #endregion

    #region Functions

    /// <summary>The rows of a variant of the chunk.</summary>
    /// <param name="variant">One of the variants.</param>
    /// <returns>Its rows.</returns>
    public static List<VisionAnnotationRow> Rows(string variant)
    {
        return [.. FRAMES.Select(frame => VisionRigFrames.Row(frame, Labels(frame, variant), VisionRigFrames.Png(frame, 0)))];
    }

    /// <summary>A taken answer of a variant.</summary>
    /// <param name="variant">One of the variants.</param>
    /// <param name="round">The fan-out it came back from.</param>
    /// <param name="bound">Whether the platform bound it.</param>
    /// <param name="archive">A text its archive's digest is made of: the order of the answers by that digest is the order of these texts' digests.</param>
    /// <returns>The answer.</returns>
    public static VisionCopy Copy(string variant, string round = VisionRunWords.MAIN, bool bound = true, string? archive = null)
    {
        var rows = Rows(variant);
        var sha = Sha256(archive ?? $"{variant}-{round}-{Guid.NewGuid():N}");
        var answer = new VisionLedgerAnswerData
        {
            Round = round,
            Bound = bound,
            LabelDigest = VisionLabelDigest.OfPackage(rows.Select(row => row.LabelDigest)),
            ImagesSha256 = sha,
            BlenderVersion = VisionRigFrames.BLENDER,
            ReaderVersion = VisionRigFrames.READER
        };

        return new VisionCopy(0, answer, () => rows)
        {
            ImagesBlobId = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(sha)).AsSpan(0, 16)),
            ImagesBytes = 1000,
            AnnotationsBlobId = Guid.NewGuid(),
            AnnotationsSha256 = Sha256(sha + "-rows")
        };
    }

    /// <summary>The case of a chunk.</summary>
    /// <param name="first">Its first answers.</param>
    /// <param name="votes">The dispute round's answers; null when it was not sent there.</param>
    /// <param name="surplus">Whether a fan-out gave it more answers than it asked for.</param>
    /// <param name="borrowable">How many unbound answers of the dispute round may be another chunk's.</param>
    /// <returns>The case.</returns>
    public static VisionChunkCase Case(IReadOnlyList<VisionCopy> first, IReadOnlyList<VisionCopy>? votes = null, bool surplus = false, int borrowable = 0)
    {
        var main = first.Where(copy => copy.Round == VisionRunWords.MAIN).ToList();
        var repair = first.Where(copy => copy.Round == VisionRunWords.REPAIR).ToList();
        var recheck = first.Where(copy => copy.Round == VisionRunWords.RECHECK).ToList();
        return new VisionChunkCase
        {
            Index = 0,
            Frames = FRAMES,
            First = first,
            TwoMachines = main.Count(copy => copy.Bound) >= 2 || repair.Count(copy => copy.Bound) >= 2 || recheck.Count(copy => copy.Bound) >= 2,
            Surplus = surplus,
            Votes = votes,
            Borrowable = borrowable,
            Answers = [.. first.Concat(votes ?? []).Select(copy => copy.Answer)]
        };
    }

    /// <summary>Settles a case on the rig's manifest.</summary>
    /// <param name="chunkCase">The case.</param>
    /// <returns>The ruling.</returns>
    public static VisionRuling Settle(VisionChunkCase chunkCase)
    {
        return VisionRulings.Settle(chunkCase, VisionRigFrames.Manifest());
    }

    /// <summary>The package digest of a variant.</summary>
    /// <param name="variant">One of the variants.</param>
    /// <returns>The digest.</returns>
    public static string Digest(string variant)
    {
        return VisionLabelDigest.OfPackage(Rows(variant).Select(row => row.LabelDigest));
    }

    /// <summary>The SHA-256 of a text, lowercase hex.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The digest.</returns>
    public static string Sha256(string text)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    #endregion

    #region Tools

    private static int[] Labels(int frame, string variant)
    {
        var labels = VisionRigFrames.Labels(frame, 0);
        if (variant == SHIFTED)
            return VisionRigFrames.Shifted(frame, labels);

        if (variant == NOISY_SHIFTED)
            return frame == 3 ? VisionRigFrames.Shifted(1, labels) : Labels(frame, B);

        if (frame != 1)
            return labels;

        var off = variant switch
        {
            B => OFF_IN_B,
            C => OFF_IN_C,
            D => OFF_IN_D,
            _ => []
        };

        var changed = (int[])labels.Clone();
        foreach (var (x, y) in off)
            changed[y * VisionRigFrames.SIDE + x] = 0;

        return changed;
    }

    #endregion
}
