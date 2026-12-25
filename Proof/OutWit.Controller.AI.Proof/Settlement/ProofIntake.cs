using MemoryPack;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// Takes in what the nodes returned for one fan-out, once, and writes what every entry came to
/// (<see cref="ProofLedgerRecordData"/>). A node's word is a claim. A result is taken only when
/// <list type="bullet">
/// <item>its ticket is one this fan-out gave out;</item>
/// <item>the platform, when it said which package's task the result came back for
/// (<see cref="ProofResultBindings"/>), said the one the ticket names: a result returned for another package is
/// no answer to either;</item>
/// <item>its reference is one a node returns: the words of a fault with a fault alone, and then no blob; for an
/// answer a digest, the size, the number of rows its package asks for and no more exports than rows;</item>
/// <item>its blob is the bytes the reference names and holds exactly the rows of the package, each one a node's
/// code could have written of its entry (<see cref="ProofIntakeKind"/>), within the bounds of
/// <see cref="ProofIntakeBounds"/>;</item>
/// <item>the exports its rows name are those its reference names (<see cref="ProofExportNames"/>): the platform
/// keeps and carries what a reference names, so another one may not be here, or not for long.</item>
/// </list>
/// Anything else is refused and counted by why, and costs its package that answer and nothing else. The blobs
/// of exports a row names are never opened here: they are an id, a digest and a size that travel on.
/// <para>
/// <b>Whose fault a failure is.</b> Whatever goes wrong while a node's blob is fetched, read and judged, of
/// whatever type, is that result's, and the run goes on: a node chose the blob and every byte of it. That
/// includes a failure of the blob service for it, which says nothing the server could tell from the node's
/// doing. What the server reads and writes of its own (its packages, its spool, its records) is another matter:
/// a failure there is counted against no node and ends the activity, which can be run again.
/// </para>
/// <para>
/// <b>Order.</b> Packages are read in the plan's order and a package's results in the order of what they hold,
/// so neither what is refused nor what is written follows from when anything came back.
/// </para>
/// </summary>
internal sealed class ProofIntake
{
    #region Fields

    private readonly ProofFanOut m_fanOut;

    private readonly ProofCheckOptionsData m_options;

    private readonly IWitBlobService m_blobs;

    private readonly ProofIntakeKind m_kind;

    private readonly long m_limit;

    private readonly Dictionary<string, int> m_rejected = new(StringComparer.Ordinal);

    private readonly Dictionary<string, int> m_faults = new(StringComparer.Ordinal);

    private readonly Dictionary<string, int> m_failures = new(StringComparer.Ordinal);

    private readonly HashSet<Guid> m_seen = [];

    private long m_kept;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the intake of a fan-out.
    /// </summary>
    /// <param name="fanOut">The fan-out.</param>
    /// <param name="options">The run's options, resolved.</param>
    /// <param name="blobs">The server's blobs.</param>
    /// <param name="limit">The most bytes of results that are kept (<see cref="ProofIntakeBounds.FAN_OUT_BYTES"/>).</param>
    public ProofIntake(ProofFanOut fanOut, ProofCheckOptionsData options, IWitBlobService blobs, long limit = ProofIntakeBounds.FAN_OUT_BYTES)
    {
        m_fanOut = fanOut;
        m_options = options;
        m_blobs = blobs;
        m_kind = ProofIntakeKind.Of(fanOut, options);
        m_limit = limit;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads and judges everything that came back.
    /// </summary>
    /// <param name="sent">The packages the fan-out sent.</param>
    /// <param name="returned">What Grid returned for them, in any order.</param>
    /// <param name="folder">A folder of the caller's own, for the working files.</param>
    /// <param name="records">The file the records are written to.</param>
    /// <param name="cancellation">The job's cancellation, looked at before every package and every result.</param>
    /// <returns>What the fan-out came to; the blob of its records is the caller's to store and to name.</returns>
    /// <exception cref="InvalidOperationException">The packages are not those of this fan-out, or one cannot be read again.</exception>
    /// <exception cref="IOException">A file of the server's own could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public async Task<ProofLedgerSectionData> RunAsync(IReadOnlyList<ProofBatchData?> sent, IReadOnlyList<ProofResultBatchData?> returned, string folder, string records,
        CancellationToken cancellation = default)
    {
        var packages = Issued(sent);
        var section = new ProofLedgerSectionData { Word = m_fanOut.Word, Packages = packages.Count };
        Distribute(packages, returned, section);

        using var spool = new ProofIntakeSpool(folder);
        var asked = new List<ProofIntakeRow>();
        var answered = new HashSet<int>();
        foreach (var package in packages)
        {
            cancellation.ThrowIfCancellationRequested();

            // Nothing is kept of an item but its index: its texts are in the set.
            var entries = await package.EntriesAsync(m_kind, m_blobs).ConfigureAwait(false);
            foreach (var entry in entries.Values)
            {
                var record = entry.Key.Length == 0 ? [] : MemoryPackSerializer.Serialize(new ProofLedgerRecordData { Index = entry.Index, Key = entry.Key, Asked = entry.Asked });
                asked.Add(new ProofIntakeRow(entry.Index, record.Length == 0 ? 0 : spool.Append(record), record.Length, package.Place, false));
            }

            await AnswersAsync(package, entries, spool, cancellation).ConfigureAwait(false);
            Count(package, entries, section, answered);
        }

        section.Entries = asked.Count;
        section.Answered = answered.Count;
        section.Rejected = Counts(m_rejected, ProofRunRefusals.RESULTS_REFUSED);
        section.Faults = Counts(m_faults, ProofResultWords.NODE_FAULTS);
        section.Failures = Counts(m_failures, ProofResultWords.EXECUTIONS);

        ProofIntakeRecords.Write(records, m_fanOut, packages, asked, spool, cancellation);
        return section;
    }

    #endregion

    #region Tools

    /// <summary>The packages as the plan of this fan-out made them: another collection is a fault of the script, not of a node.</summary>
    private List<ProofIntakePackage> Issued(IReadOnlyList<ProofBatchData?> sent)
    {
        var tickets = new HashSet<string>(StringComparer.Ordinal);
        var packages = new List<ProofIntakePackage>(sent.Count);
        foreach (var package in sent)
        {
            if (package == null || package.Verification != m_fanOut.Verification || package.RequiredControllerVersion != ControllerBuildInfo.VERSION
                || package.EntryCount is < 1 or > ProofPackageCodec.MAX_ENTRIES || !ProofTickets.IsWellFormed(package.Ticket) || !tickets.Add(package.Ticket)
                || package.Options == null || !package.Options.Is(m_options))
                throw new InvalidOperationException($"The packages given are not those the plan of '{m_fanOut.Word}' made for this run.");

            packages.Add(new ProofIntakePackage(packages.Count, package));
        }

        return packages;
    }

    /// <summary>Gives every result to the package it answers, or counts why it answers none.</summary>
    private void Distribute(List<ProofIntakePackage> packages, IReadOnlyList<ProofResultBatchData?> returned, ProofLedgerSectionData section)
    {
        var byTicket = packages.ToDictionary(package => package.Package.Ticket, StringComparer.Ordinal);
        foreach (var reference in returned.OfType<ProofResultBatchData>())
        {
            // The package whose task the result came back for: the platform's word when it gave one, the result's own otherwise.
            var bound = ProofResultBindings.TicketOf(reference);
            var returnedFor = byTicket.GetValueOrDefault(bound ?? reference.Ticket ?? "");
            section.Results++;
            section.Bound += bound == null ? 0 : 1;
            section.SentBytes += returnedFor?.Package.EntriesBytes ?? 0;

            // A text that is no ticket is none this fan-out gave out, however long it is.
            if (reference.Ticket is not { } ticket || !ProofTickets.IsWellFormed(ticket) || !byTicket.TryGetValue(ticket, out var package))
                Reject(returnedFor, ProofRunRefusals.UNKNOWN_TICKET);
            else if (bound != null && !string.Equals(bound, ticket, StringComparison.Ordinal))
                Reject(returnedFor, ProofRunRefusals.OTHER_PACKAGE);
            else
                package.Returned.Add((reference, bound != null));
        }
    }

    /// <summary>Reads what came back for one package, in the order of what it holds.</summary>
    private async Task AnswersAsync(ProofIntakePackage package, IReadOnlyDictionary<int, ProofIntakeEntry> entries, ProofIntakeSpool spool, CancellationToken cancellation)
    {
        var ordered = package.Returned
            .OrderBy(result => result.Reference.FaultCode ?? "", StringComparer.Ordinal)
            .ThenBy(result => result.Reference.Sha256 ?? "", StringComparer.Ordinal)
            .ThenByDescending(result => result.Bound)
            .ThenBy(result => result.Reference.ResultsBlobId)
            .ToList();

        foreach (var (reference, bound) in ordered)
        {
            cancellation.ThrowIfCancellationRequested();

            if (reference.FaultCode is not { Length: 0 })
            {
                if (IsFault(reference))
                {
                    m_faults[reference.FaultCode] = m_faults.GetValueOrDefault(reference.FaultCode) + 1;
                    package.Failed(reference.FaultCode);
                    package.Faults++;
                }
                else
                {
                    Reject(package, ProofRunRefusals.CONTENT);
                }

                continue;
            }

            if (reference.FaultMessage is not { Length: 0 } || reference.ResultCount != package.Package.EntryCount || reference.Degree < 0 || reference.Kills < 0 || reference.Restarts < 0
                || reference.PeakBytes < 0 || !ProofExportNames.IsWellFormed(reference.ExportBlobIds, ProofExportNames.OF_A_ROW * reference.ResultCount))
            {
                Reject(package, ProofRunRefusals.CONTENT);
                continue;
            }

            // One more than were asked for says that there are too many; the others are not read.
            if (package.Answers.Count > m_fanOut.Copies)
            {
                Reject(package, ProofRunWords.SURPLUS);
                continue;
            }

            // A text that is no digest names no bytes: nothing is fetched for it. The same blob twice is one answer.
            if (reference.ResultsBlobId == Guid.Empty || !ProofPackageCodec.IsDigest(reference.Sha256))
                Reject(package, ProofRunRefusals.UNREADABLE);
            else if (!m_seen.Add(reference.ResultsBlobId))
                Reject(package, ProofRunRefusals.DUPLICATE);
            else if (await LocateAsync(reference, package).ConfigureAwait(false) is not { } path)
                Reject(package, ProofRunRefusals.UNREADABLE);
            else
                Read(package, path, reference, bound, entries, spool);
        }

        if (package.Answers.Count <= m_fanOut.Copies)
            return;

        // Which of them is the answer cannot be told: the entries are asked again, or none of them counts.
        package.Surplus = m_fanOut.KeepsSurplus;
        if (package.Surplus)
            return;

        for (var answer = 0; answer < package.Answers.Count; answer++)
            Reject(package, ProofRunWords.SURPLUS);

        package.Answers.Clear();
    }

    /// <summary>
    /// Whether a reference with a fault code is the one a node returns for a package it could not work on: a code
    /// of the nodes' list, its sentence, and nothing of an answer.
    /// </summary>
    private static bool IsFault(ProofResultBatchData reference)
    {
        return ProofResultWords.NODE_FAULTS.Contains(reference.FaultCode, StringComparer.Ordinal) && reference.ResultsBlobId == Guid.Empty && reference.Sha256 is { Length: 0 }
               && reference is { ResultCount: 0, SizeBytes: 0, ExportBlobIds: null or { Count: 0 } } && ProofRowTexts.IsMessage(reference.FaultMessage);
    }

    /// <summary>
    /// The local file of a result's blob when it is there, is of the size its reference states and no larger than
    /// one of its package may be, and is the bytes the reference names; null otherwise, whatever failed.
    /// </summary>
    private async Task<string?> LocateAsync(ProofResultBatchData reference, ProofIntakePackage package)
    {
        try
        {
            if (reference.SizeBytes > ProofIntakeBounds.BlobBytes(package.Package.EntryCount) || m_kept + reference.SizeBytes > m_limit)
                return null;

            var path = await m_blobs.GetLocalPathAsync(reference.ResultsBlobId).ConfigureAwait(false);

            return new FileInfo(path).Length == reference.SizeBytes && string.Equals(ProofPackageCodec.HashFile(path), reference.Sha256, StringComparison.Ordinal) ? path : null;
        }
        catch (Exception exception) when (IsOfTheResult(exception))
        {
            return null;
        }
    }

    /// <summary>Takes a result's rows in, or refuses it and leaves nothing of it.</summary>
    private void Read(ProofIntakePackage package, string path, ProofResultBatchData reference, bool bound, IReadOnlyDictionary<int, ProofIntakeEntry> entries, ProofIntakeSpool spool)
    {
        var mark = spool.Length;
        var answer = new ProofIntakeAnswer { Bytes = reference.SizeBytes };
        var named = (reference.ExportBlobIds ?? []).ToHashSet();
        var met = new HashSet<Guid>();
        var reason = ReadRows(package, path, named, met, bound, entries, spool, answer);

        // Exactly the package's entries: none missing, none twice (a row of another one was refused already); and
        // no export named that no row has.
        if (reason == null && (answer.Rows.Count != entries.Count || answer.Rows.DistinctBy(row => row.Index).Count() != entries.Count || met.Count != named.Count))
            reason = ProofRunRefusals.CONTENT;

        if (reason != null)
        {
            spool.Rewind(mark);
            Reject(package, reason);
            return;
        }

        m_kept += answer.Bytes;
        package.Answers.Add(answer);
    }

    /// <summary>
    /// Reads the rows, one at a time, each judged before it is kept, and notes the exports they name, each of which
    /// the reference has to name too. What the node's bytes make the reading throw is the result's; what the spool
    /// throws is the server's and goes on up.
    /// </summary>
    private string? ReadRows(ProofIntakePackage package, string path, HashSet<Guid> named, HashSet<Guid> met, bool bound, IReadOnlyDictionary<int, ProofIntakeEntry> entries, ProofIntakeSpool spool,
        ProofIntakeAnswer answer)
    {
        using var rows = new ProofIntakeFrames(path, m_fanOut.Rows, ProofIntakeBounds.RowsBytes(entries.Count));
        while (true)
        {
            (int Index, ProofLedgerCopyData Copy) row;
            byte[] image;
            try
            {
                if (rows.Next() is not { } frame)
                    return null;

                if (answer.Rows.Count == entries.Count || m_kind.Take(frame, package.Package.Ticket, entries) is not { } taken)
                    return ProofRunRefusals.CONTENT;

                row = taken;
                image = MemoryPackSerializer.Serialize(row.Copy);
            }
            catch (Exception exception) when (IsOfTheResult(exception))
            {
                return ProofRunRefusals.UNREADABLE;
            }

            if (m_kind.ExportOf(row.Copy) is { } export)
            {
                if (!named.Contains(export.BlobId))
                    return ProofRunRefusals.CONTENT;

                met.Add(export.BlobId);
                answer.ExportedBytes += export.BlobBytes;
            }

            answer.Rows.Add(new ProofIntakeRow(row.Index, spool.Append(image), image.Length, package.Place, bound));
            var execution = m_kind.ExecutionOf(row.Copy);
            if (m_kind.IsAnswer(row.Copy))
                answer.Answered.Add(row.Index);
            else if (execution != ProofResultWords.NONE)
                answer.Failures[execution] = answer.Failures.GetValueOrDefault(execution) + 1;
        }
    }

    /// <summary>Counts a package's taken answers into the fan-out.</summary>
    private void Count(ProofIntakePackage package, IReadOnlyDictionary<int, ProofIntakeEntry> entries, ProofLedgerSectionData section, HashSet<int> answered)
    {
        section.Complete += package.Answers.Count >= m_fanOut.Copies ? 1 : 0;
        section.Unanswered += package.Answers.Count == 0 ? 1 : 0;
        section.Faulted += package.Answers.Count == 0 && package.Faults > 1 ? 1 : 0;

        var fetched = entries.Values.Sum(entry => entry.Asked?.Solution.BlobBytes ?? 0)
                      + entries.Values.Select(entry => entry.Asked?.Challenge).OfType<ProofExportBlobData>().DistinctBy(export => export.BlobId).Sum(export => export.BlobBytes);
        foreach (var answer in package.Answers)
        {
            section.Rows += answer.Rows.Count;
            section.ReturnedBytes += answer.Bytes;
            section.ExportedBytes += answer.ExportedBytes;
            section.FetchedBytes += fetched;
            answered.UnionWith(answer.Answered);
            foreach (var (word, count) in answer.Failures)
                m_failures[word] = m_failures.GetValueOrDefault(word) + count;
        }
    }

    private void Reject(ProofIntakePackage? package, string reason)
    {
        m_rejected[reason] = m_rejected.GetValueOrDefault(reason) + 1;
        package?.Failed(reason);
    }

    /// <summary>The counts by word, in the order of a list, those of 0 left out.</summary>
    private static List<ProofCountData> Counts(IReadOnlyDictionary<string, int> counts, IReadOnlyList<string> words)
    {
        return [.. words.Where(counts.ContainsKey).Select(word => ProofCountData.Of(word, counts[word]))];
    }

    /// <summary>
    /// Whether an exception met while a node's blob is fetched, read or judged is taken as that result's fault:
    /// every one but the two that say the process itself is out of room, and a cancellation, which is the job's.
    /// </summary>
    private static bool IsOfTheResult(Exception exception)
    {
        return exception is not (OutOfMemoryException or InsufficientExecutionStackException or OperationCanceledException);
    }

    #endregion
}
