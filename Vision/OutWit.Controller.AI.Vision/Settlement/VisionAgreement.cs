using OutWit.Controller.AI.Vision.Model.Annotations;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// Whether two answers of a chunk agree: their package label digests are equal (<c>digest</c>), or every frame of
/// one is within the tolerance of the other's (<c>tolerance</c>, <see cref="VisionRowComparison.CompareChunks"/>);
/// otherwise they <c>differ</c>. Equal digests are told without the rows. Each pair is compared once a chunk.
/// </summary>
internal sealed class VisionAgreement
{
    #region Fields

    private readonly Dictionary<(VisionCopy, VisionCopy), string> m_compared = new();

    #endregion

    #region Functions

    /// <summary>How two answers compare.</summary>
    /// <param name="a">One answer.</param>
    /// <param name="b">The other.</param>
    /// <returns>One of <see cref="VisionRowComparison.RESULTS"/>.</returns>
    public string Compare(VisionCopy a, VisionCopy b)
    {
        if (ReferenceEquals(a, b) || string.Equals(a.LabelDigest, b.LabelDigest, StringComparison.Ordinal))
            return VisionRowComparison.DIGEST;

        if (m_compared.TryGetValue((a, b), out var known) || m_compared.TryGetValue((b, a), out known))
            return known;

        var compared = VisionRowComparison.CompareChunks(a.Rows, b.Rows);
        m_compared[(a, b)] = compared;
        return compared;
    }

    /// <summary>Whether two answers agree: equal digests, or every frame within the tolerance.</summary>
    /// <param name="a">One answer.</param>
    /// <param name="b">The other.</param>
    /// <returns>True when they agree.</returns>
    public bool Agree(VisionCopy a, VisionCopy b)
    {
        return Compare(a, b) != VisionRowComparison.DIFFER;
    }

    /// <summary>Whether every two of some answers agree.</summary>
    /// <param name="copies">The answers.</param>
    /// <returns>True when every pair agrees.</returns>
    public bool AllAgree(IReadOnlyList<VisionCopy> copies)
    {
        for (var i = 0; i < copies.Count; i++)
        {
            for (var j = i + 1; j < copies.Count; j++)
            {
                if (!Agree(copies[i], copies[j]))
                    return false;
            }
        }

        return true;
    }

    #endregion
}
