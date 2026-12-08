using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// One package the server sent, while its answers are read: what came back for it, why a result was refused,
/// and what was taken. Its entries are read again from the server's own blob, once, and forgotten with it.
/// </summary>
internal sealed class ProofIntakePackage
{
    #region Constructors

    /// <summary>Makes the package's account.</summary>
    /// <param name="place">Its place among the packages sent.</param>
    /// <param name="package">Its reference.</param>
    public ProofIntakePackage(int place, ProofBatchData package)
    {
        Place = place;
        Package = package;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads the package's entries again.
    /// </summary>
    /// <param name="kind">The rules of the fan-out's rows.</param>
    /// <param name="blobs">The server's blobs.</param>
    /// <returns>The entries, by index.</returns>
    /// <exception cref="InvalidOperationException">The server's own package cannot be read again: nothing that came back for it can be held to it.</exception>
    public async Task<IReadOnlyDictionary<int, ProofIntakeEntry>> EntriesAsync(ProofIntakeKind kind, IWitBlobService blobs)
    {
        try
        {
            var path = await blobs.GetLocalPathAsync(Package.EntriesBlobId).ConfigureAwait(false);
            ProofPackageRules.EnsureBlob(Package, path);

            var entries = kind.Entries(path, Package.EntryCount).ToList();
            ProofPackageReader.EnsureIndices([.. entries.Select(entry => entry.Index)], Package.IndexDigest);
            return entries.ToDictionary(entry => entry.Index);
        }
        catch (ProofPackageException refused)
        {
            throw new InvalidOperationException($"A package the server sent cannot be read again: {refused.Message}.", refused);
        }
    }

    /// <summary>Counts a result that gave nothing.</summary>
    /// <param name="word">Why: a fault of a node, or why the result was refused.</param>
    public void Failed(string word)
    {
        Words[word] = Words.GetValueOrDefault(word) + 1;
    }

    /// <summary>
    /// What the machines, or the server about them, said of the package: the word said most often, of equal ones
    /// the first of the documents' list, so that it follows from what came and not from when.
    /// </summary>
    /// <returns>The word; <c>no_answer</c> when nothing was said.</returns>
    public string Fate()
    {
        var fate = ProofRunRefusals.NO_ANSWER;
        var most = 0;
        foreach (var word in ProofRunRefusals.NO_RESULT_CODES)
        {
            if (Words.GetValueOrDefault(word) <= most)
                continue;

            fate = word;
            most = Words[word];
        }

        return fate;
    }

    #endregion

    #region Properties

    /// <summary>Its place among the packages sent.</summary>
    public int Place { get; }

    /// <summary>Its reference.</summary>
    public ProofBatchData Package { get; }

    /// <summary>The results that name it and were not told to be another's.</summary>
    public List<(ProofResultBatchData Reference, bool Bound)> Returned { get; } = [];

    /// <summary>The answers taken.</summary>
    public List<ProofIntakeAnswer> Answers { get; } = [];

    /// <summary>The results that said a node could not work on the package.</summary>
    public int Faults { get; set; }

    /// <summary>Whether more answers came than were asked for, and were kept.</summary>
    public bool Surplus { get; set; }

    private Dictionary<string, int> Words { get; } = new(StringComparer.Ordinal);

    #endregion
}
