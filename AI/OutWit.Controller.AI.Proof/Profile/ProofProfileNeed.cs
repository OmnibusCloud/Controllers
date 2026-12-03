namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The disk a part takes: to fetch, while it is made, and when it is held.
/// </summary>
/// <param name="Fetch">The bytes of its archive that are not there yet; the archive is removed once the part is held.</param>
/// <param name="Making">The most its files take while it is made, beside the archive.</param>
/// <param name="Held">What its files take once it is held.</param>
internal sealed record ProofProfileNeed(long Fetch, long Making, long Held)
{
    #region Constants

    /// <summary>What a file takes beyond its bytes, counted generously: one allocation unit of a common file system.</summary>
    public const long FILE = 4096;

    /// <summary>What is left free beside a preparation.</summary>
    public const long MARGIN = 1L << 30;

    #endregion

    #region Functions

    /// <summary>
    /// The free disk that parts made one after another need: the most they take together at any
    /// time, and the margin.
    /// </summary>
    /// <param name="parts">The parts' needs, in the order they are made.</param>
    /// <returns>The bytes; 0 when no part is to be made.</returns>
    public static long Of(IReadOnlyCollection<ProofProfileNeed> parts)
    {
        var held = 0L;
        var most = 0L;
        foreach (var part in parts)
        {
            most = Math.Max(most, held + part.Fetch + part.Making);
            held += part.Held;
        }

        return parts.Count == 0 ? 0 : Math.Max(most, held) + MARGIN;
    }

    #endregion
}
