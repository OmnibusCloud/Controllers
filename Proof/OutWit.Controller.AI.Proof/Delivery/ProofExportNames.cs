namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// The exports a reference names beside its blob. The platform keeps and carries the blobs that a parameter or
/// a returned value names, and does not look inside one for more: an export that only an entry or a row names
/// goes with its upload's own short term, and never reaches a machine, or a server, that stores its blobs
/// elsewhere. So a package's reference names every export its entries need and an answer's every export its
/// rows have, and each side holds the other to it.
/// </summary>
internal static class ProofExportNames
{
    #region Constants

    /// <summary>The most exports an entry needs: a confirmation's candidate and its challenge.</summary>
    public const int OF_AN_ENTRY = 2;

    /// <summary>The most exports a row has.</summary>
    public const int OF_A_ROW = 1;

    #endregion

    #region Functions

    /// <summary>What the reference of a package names.</summary>
    /// <typeparam name="T">What an entry is; of them only a confirmation needs exports.</typeparam>
    /// <param name="entries">The entries.</param>
    /// <returns>The exports' blobs, each once, in the order the entries name them; null when they name none.</returns>
    public static List<Guid>? Needed<T>(IEnumerable<T> entries) where T : class
    {
        return Of(entries.OfType<ProofConfirmEntryData>().SelectMany(entry => new[] { entry.Solution, entry.Challenge }));
    }

    /// <summary>The blobs of some exports.</summary>
    /// <param name="exports">The exports' records; null where there is none.</param>
    /// <returns>The blobs, each once, in the order of the records; null when there is none.</returns>
    public static List<Guid>? Of(IEnumerable<ProofExportBlobData?> exports)
    {
        var named = exports.OfType<ProofExportBlobData>().Select(export => export.BlobId).Where(blob => blob != Guid.Empty).Distinct().ToList();
        return named.Count == 0 ? null : named;
    }

    /// <summary>Whether a reference names exports as one of this controller does: blobs, each once, no more than there can be.</summary>
    /// <param name="named">What it names; null for none.</param>
    /// <param name="most">How many there can be.</param>
    /// <returns>True when it does.</returns>
    public static bool IsWellFormed(IReadOnlyCollection<Guid>? named, int most)
    {
        return named == null || (named.Count <= most && !named.Contains(Guid.Empty) && named.Distinct().Count() == named.Count);
    }

    #endregion
}
