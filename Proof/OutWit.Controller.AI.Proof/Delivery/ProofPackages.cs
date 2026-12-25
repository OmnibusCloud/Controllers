using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// The host's side of a package: its entries are written into a file (<see cref="ProofPackageWriter"/>), the
/// file is stored as a blob, and what goes to a node is the reference. Every reference carries a ticket of its
/// own (<see cref="ProofTickets"/>), the version of the controller the job runs on, the digest of the entries it
/// holds, the profile, and the run's options. Which entries make a package is the plan's: this makes one.
/// </summary>
internal static class ProofPackages
{
    #region Constants

    private const string FILE = "proof-package.bin";

    #endregion

    #region Functions

    /// <summary>
    /// Writes entries as a package and stores it.
    /// </summary>
    /// <typeparam name="T">What an entry is.</typeparam>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="folder">A folder of the caller's own; the file is made in it and removed once it is stored.</param>
    /// <param name="kind">What the entries are.</param>
    /// <param name="verification">What is asked of a node.</param>
    /// <param name="entries">The entries: 1 to <see cref="ProofPackageCodec.MAX_ENTRIES"/>.</param>
    /// <param name="index">An entry's index.</param>
    /// <param name="options">The run's options, resolved.</param>
    /// <returns>The reference.</returns>
    /// <exception cref="ArgumentException">There are no entries, or more than a node takes.</exception>
    /// <exception cref="IOException">The file could not be written.</exception>
    public static async Task<ProofBatchData> PublishAsync<T>(IWitBlobService blobs, string folder, ProofPackageKind kind, string verification, IReadOnlyCollection<T> entries, Func<T, int> index,
        ProofCheckOptionsData options) where T : class
    {
        if (entries.Count is < 1 or > ProofPackageCodec.MAX_ENTRIES)
            throw new ArgumentException($"a package holds 1 to {ProofPackageCodec.MAX_ENTRIES} entries, not {entries.Count}", nameof(entries));

        var path = Path.Combine(folder, $"{Guid.NewGuid():N}-{FILE}");
        try
        {
            ProofPackageWriter.Write(path, kind, entries);
            return new ProofBatchData
            {
                Verification = verification,
                EntriesSha256 = ProofPackageCodec.HashFile(path),
                EntriesBytes = new FileInfo(path).Length,
                EntryCount = entries.Count,
                IndexDigest = ProofTickets.IndexDigest(entries.Select(index)),
                Ticket = ProofTickets.New(),
                RequiredControllerVersion = ControllerBuildInfo.VERSION,
                ProfileId = ProofProfilePins.ID,
                ProfileManifestSha256 = ProofProfilePins.MANIFEST_SHA256,
                Options = options.Clone(),
                ExportBlobIds = ProofExportNames.Needed(entries),
                EntriesBlobId = await blobs.UploadFileAsync(path).ConfigureAwait(false)
            };
        }
        finally
        {
            ProofNodeFolders.RemoveFile(path);
        }
    }

    #endregion
}
