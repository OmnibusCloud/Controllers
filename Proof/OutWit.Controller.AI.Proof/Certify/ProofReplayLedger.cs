using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The ledger of a <c>replay</c> as the server's activities use it: one blob written anew by every activity of the run,
/// which holds the round in hand to the run's order (each round planned, then taken in, once, in the order of
/// <see cref="ProofReplayStep.ROUNDS"/>). An activity that is run again over the same ledger finds it as it was.
/// </summary>
internal sealed class ProofReplayLedger
{
    #region Constants

    private const string FILE = "proof-replay-ledger.bin";

    #endregion

    #region Fields

    private readonly IWitBlobService m_blobs;

    #endregion

    #region Constructors

    /// <summary>Makes the ledger of a run's data.</summary>
    /// <param name="data">The data.</param>
    /// <param name="blobs">The server's blobs.</param>
    public ProofReplayLedger(ProofReplayLedgerData data, IWitBlobService blobs)
    {
        Data = data;
        m_blobs = blobs;
    }

    #endregion

    #region Functions

    /// <summary>Opens a ledger.</summary>
    /// <param name="blobId">Its blob.</param>
    /// <param name="blobs">The server's blobs.</param>
    /// <returns>The ledger.</returns>
    /// <exception cref="InvalidOperationException">The blob is no ledger of a replay this version of the controller wrote.</exception>
    public static async Task<ProofReplayLedger> OpenAsync(Guid blobId, IWitBlobService blobs)
    {
        return new ProofReplayLedger(ProofReplayLedgerFile.Read(await blobs.GetLocalPathAsync(blobId).ConfigureAwait(false)), blobs);
    }

    /// <summary>Stores the ledger as a blob of its own.</summary>
    /// <param name="folder">A folder of the caller's own; the file is made in it and removed.</param>
    /// <returns>The blob.</returns>
    /// <exception cref="IOException">The file could not be written.</exception>
    public async Task<Guid> StoreAsync(string folder)
    {
        var path = Path.Combine(folder, $"{Guid.NewGuid():N}-{FILE}");
        try
        {
            ProofReplayLedgerFile.Write(path, Data);
            return await m_blobs.UploadFileAsync(path).ConfigureAwait(false);
        }
        finally
        {
            ProofNodeFolders.RemoveFile(path);
        }
    }

    /// <summary>
    /// Holds a round to the run's order: it is planned, and then taken in with the packages it sent, when every round
    /// before it was taken in.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <param name="again">Whether it is the round sent again.</param>
    /// <exception cref="InvalidOperationException">It is not the next.</exception>
    public void EnsureNext(ProofReplayStep step, bool again)
    {
        if (Data.Documents.Count > 0)
            throw new InvalidOperationException("The replay is certified: no round is planned or taken in any more.");

        var place = step.Round(again);
        if (place != Data.Rounds.Count)
        {
            var expected = Data.Rounds.Count < ProofReplayStep.ROUNDS.Count ? $"'{ProofReplayStep.ROUNDS[Data.Rounds.Count]}'" : "the certificate";
            throw new InvalidOperationException($"The replay's next is {expected}, not '{ProofReplayStep.ROUNDS[place]}'.");
        }
    }

    /// <summary>A round as it stands.</summary>
    /// <param name="step">The step.</param>
    /// <param name="again">Whether it is the round sent again.</param>
    /// <returns>The round; null when it was not planned yet.</returns>
    public ProofReplayRoundData? Round(ProofReplayStep step, bool again)
    {
        var place = step.Round(again);
        return place < Data.Rounds.Count ? Data.Rounds[place] : null;
    }

    /// <summary>Holds a run to having every round taken in and no document yet: then it can be certified.</summary>
    /// <exception cref="InvalidOperationException">A round is missing, or it was certified.</exception>
    public void EnsureWhole()
    {
        if (Data.Documents.Count > 0)
            throw new InvalidOperationException("The replay is certified already.");

        if (Data.Rounds.Count < ProofReplayStep.ROUNDS.Count)
            throw new InvalidOperationException($"The replay cannot be certified yet: its next round is '{ProofReplayStep.ROUNDS[Data.Rounds.Count]}'.");
    }

    /// <summary>A document of a certified run.</summary>
    /// <param name="word">Its word.</param>
    /// <returns>The document.</returns>
    /// <exception cref="InvalidOperationException">The run was not certified.</exception>
    public ProofLedgerDocumentData Document(string word)
    {
        return Data.Documents.Find(document => document.Word == word) ?? throw new InvalidOperationException("The replay is not certified yet: it has no documents before 'Proof.Certify'.");
    }

    #endregion

    #region Properties

    /// <summary>What the ledger says.</summary>
    public ProofReplayLedgerData Data { get; }

    /// <summary>Whether the revision is the <c>check</c> profile's.</summary>
    public bool Pinned => ProofReplayCapsPlan.IsPinned(Data.Inputs.Manifest);

    /// <summary>Whether the project is the compiled form.</summary>
    public bool Compiled => Data.Inputs.Manifest.Form == ProofRunWords.COMPILED;

    #endregion
}
