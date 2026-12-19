using System.Diagnostics;
using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What a part is made with: its folder in the store, the fetcher, the toolchain's programs, and
/// who hears how it goes.
/// </summary>
internal sealed class ProofProfileMaking
{
    #region Constants

    private const int CLEARS = 20;

    private static readonly TimeSpan CLEAR_AGAIN = TimeSpan.FromMilliseconds(500);

    #endregion

    #region Fields

    private readonly IProofProfileProgress? m_progress;
    private long m_shown;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the surroundings of one part.
    /// </summary>
    /// <param name="progress">Hears how it goes; null: nobody does.</param>
    public ProofProfileMaking(IProofProfileProgress? progress)
    {
        m_progress = progress;
    }

    #endregion

    #region Functions

    /// <summary>Tells that a step begins, and starts its clock.</summary>
    /// <param name="part">The part.</param>
    /// <param name="stage">What is done with it.</param>
    /// <returns>The clock.</returns>
    public Stopwatch Begin(ProofProfilePart part, ProofProfileStage stage)
    {
        Interlocked.Exchange(ref m_shown, 0);
        m_progress?.Step(part.Kind, stage);
        return Stopwatch.StartNew();
    }

    /// <summary>Tells how far a step is. Told from several threads, it passes on only what is further than before.</summary>
    /// <param name="part">The part.</param>
    /// <param name="stage">What is done with it.</param>
    /// <param name="done">The bytes done.</param>
    /// <param name="total">The bytes in all.</param>
    public void Show(ProofProfilePart part, ProofProfileStage stage, long done, long total)
    {
        if (m_progress == null)
            return;

        lock (m_progress)
        {
            if (stage != ProofProfileStage.Fetch && done <= m_shown)
                return;

            m_shown = done;
            m_progress.Bytes(part.Kind, stage, done, total);
        }
    }

    /// <summary>Fetches a part's archive into the store.</summary>
    /// <param name="part">The part.</param>
    /// <param name="token">Cancels the fetch.</param>
    /// <returns>The archive's file, held to its pinned SHA-256.</returns>
    /// <exception cref="ProofProfileException">The archive could not be fetched.</exception>
    /// <exception cref="OperationCanceledException">The fetch was cancelled.</exception>
    public async Task<string> FetchAsync(ProofProfilePart part, CancellationToken token)
    {
        var archive = part.Archive ?? throw new InvalidOperationException("The part is made from no archive.");
        var file = Store.FileOf(archive);
        var clock = Begin(part, ProofProfileStage.Fetch);
        var fetched = await Fetcher.FetchAsync(archive, file, have => Show(part, ProofProfileStage.Fetch, have, archive.Bytes), token).ConfigureAwait(false);
        Report.Add(new ProofProfileStepReport { Part = part.Kind, Stage = ProofProfileStage.Fetch, Seconds = clock.Elapsed.TotalSeconds, Bytes = fetched.Bytes });
        if (fetched.Resumed == archive.Bytes)
            Report.Say($"{part.Kind}: the archive was there whole, left by an earlier preparation; it is unpacked again");
        else if (fetched.Resumed > 0)
            Report.Say($"{part.Kind}: the fetch went on from the {fetched.Resumed} bytes an earlier preparation had left, of {archive.Bytes}");

        return file;
    }

    /// <summary>
    /// Reads the files that were made and holds them to the pinned list.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="bytes">How many bytes they should have, for the progress.</param>
    /// <param name="token">Cancels the reading.</param>
    /// <returns>The list.</returns>
    /// <exception cref="OperationCanceledException">The reading was cancelled.</exception>
    public ProofProfileList Verify(ProofProfilePart part, long bytes, CancellationToken token)
    {
        var clock = Begin(part, ProofProfileStage.Verify);
        var list = ProofProfileList.Of(Files, read => Show(part, ProofProfileStage.Verify, read, bytes), token);
        Report.Add(new ProofProfileStepReport
        {
            Part = part.Kind, Stage = ProofProfileStage.Verify, Seconds = clock.Elapsed.TotalSeconds, Bytes = list.Bytes, Files = list.Entries.Count
        });
        return list;
    }

    /// <summary>
    /// Removes a folder the part was made with, which is not to be held with it. A file that was just
    /// written may be open in a scanner of the machine: the removal is tried again for a while.
    /// </summary>
    /// <param name="folder">The folder, in <see cref="Staged"/>.</param>
    /// <param name="token">Cancels the wait.</param>
    /// <exception cref="ProofProfileException">The folder could not be removed.</exception>
    /// <exception cref="OperationCanceledException">The wait was cancelled.</exception>
    public void Clear(string folder, CancellationToken token)
    {
        for (var attempt = 1; !ProofProfileRemoval.Remove(Store.Folder, folder); attempt++)
        {
            if (attempt == CLEARS)
                throw new ProofProfileException(ProofProfileFault.Files, "what a part was made with could not be removed");

            token.WaitHandle.WaitOne(CLEAR_AGAIN);
            token.ThrowIfCancellationRequested();
        }
    }

    #endregion

    #region Properties

    /// <summary>The folder the part is made in: the store's, empty, and this part's alone.</summary>
    public required string Staged { get; init; }

    /// <summary>The store.</summary>
    public required ProofProfileStore Store { get; init; }

    /// <summary>What archives are fetched with.</summary>
    public required ProofProfileFetcher Fetcher { get; init; }

    /// <summary>The toolchain's programs.</summary>
    public required IProofProfileTools Tools { get; init; }

    /// <summary>What was done.</summary>
    public required ProofProfileReport Report { get; init; }

    /// <summary>The toolchain in its place in the store; null while the toolchain itself is made.</summary>
    public ProofLeanSetup? Toolchain { get; init; }

    /// <summary>The folder the part's files go to.</summary>
    public string Files => Path.Combine(Staged, ProofProfileHeld.FILES);

    #endregion
}
