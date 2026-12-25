using System.Security.Cryptography;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// The host's reading of one fan-out: every result is put to the chunk it came back for, then taken, refused
/// with one of Smt's words, or counted as a node's fault. A result is refused, never compared, when:
/// <list type="bullet">
/// <item>it names no chunk the fan-out sent (<c>unknown_ticket</c>);</item>
/// <item>the platform returned it for the task of another chunk, or for two (<c>other_package</c>);</item>
/// <item>its blob ids are another result's (<c>duplicate</c>);</item>
/// <item>a blob is not there, or its bytes are not the SHA-256 the result names (<c>unreadable</c>);</item>
/// <item>its rows are not exactly the chunk's frames, a row does not hold (its masks, boxes, counts, digest), the
/// package digest it claims is not the one of its rows, a row is not of the resolution the task asked for, the
/// archive breaks what Render writes, or the result's words are not Render's (<c>content</c>);</item>
/// <item>the dispute round gave a chunk more answers than the three it asked for (<c>surplus</c>, every one).</item>
/// </list>
/// In the main and the repair rounds a chunk with more answers than two is marked, and goes to the dispute
/// round. The results are read in an order that follows from what they name, never from the order they came
/// back in. A result's rows are read and held here and let go: the settlement reads them again when it
/// compares or takes them (<see cref="VisionCopy"/>). Its archive is read once: the checker reads it through a pass
/// that computes the file's SHA-256 from the same bytes (<see cref="VisionArchivePass"/>), and the bytes read are
/// counted (<see cref="VisionBlobReads"/>).
/// </summary>
internal static partial class VisionIntake
{
    #region Constants

    /// <summary>What a Blender version a result names may look like: Render writes <c>Blender</c> and Blender's own version string.</summary>
    private const string BLENDER_PATTERN = @"^Blender [0-9]{1,4}(\.[0-9]{1,4}){1,3}( [A-Za-z]{1,16})?$";

    /// <summary>What the EXR reader a result names may look like.</summary>
    private const string READER_PATTERN = @"^TinyEXR\.NET [0-9]{1,4}(\.[0-9]{1,4}){2}$";

    #endregion

    #region Functions

    /// <summary>Reads one fan-out.</summary>
    /// <param name="name">The fan-out: one of <see cref="VisionRunWords.ROUNDS"/>.</param>
    /// <param name="plan">The run's chunks.</param>
    /// <param name="issued">The chunks the fan-out sent, by their index in the plan.</param>
    /// <param name="returned">What came back.</param>
    /// <param name="copiesAsked">How many copies of a chunk it asked for at most.</param>
    /// <param name="surplusIsSuspect">Whether a chunk with more answers than asked for is marked for a dispute (main, repair) or loses them all (dispute).</param>
    /// <param name="context">The blobs, and the blob ids seen so far in the run.</param>
    /// <param name="cancellation">Ends the reading.</param>
    /// <returns>The round.</returns>
    public static async Task<VisionRound> ReadAsync(string name, VisionPlan plan, IReadOnlyList<int> issued, IEnumerable<RenderAnnotatedBatchData?> returned,
        int copiesAsked, bool surplusIsSuspect, VisionIntakeContext context, CancellationToken cancellation)
    {
        var round = new VisionRound { Name = name, CopiesAsked = copiesAsked, Issued = issued };
        var sent = issued.ToHashSet();

        var ordered = returned
            .OfType<RenderAnnotatedBatchData>()
            .OrderBy(result => result.TaskIndex)
            .ThenBy(result => result.FirstFrame)
            .ThenBy(result => result.LastFrame)
            .ThenBy(result => result.SceneBlobId)
            .ThenBy(result => result.Fault ?? "", StringComparer.Ordinal)
            .ThenBy(result => result.LabelDigest ?? "", StringComparer.Ordinal)
            .ThenBy(result => result.ImagesSha256 ?? "", StringComparer.Ordinal)
            .ThenBy(result => result.AnnotationsSha256 ?? "", StringComparer.Ordinal)
            .ThenBy(result => result.ImagesBlobId)
            .ThenBy(result => result.AnnotationsBlobId);

        foreach (var result in ordered)
        {
            cancellation.ThrowIfCancellationRequested();

            // The chunk whose task the result came back for: the platform's word when it gave one, the
            // result's own otherwise. The result counts for that chunk, taken or refused.
            var told = VisionAnswerBindings.IsTold(result);
            var bound = told && VisionAnswerBindings.ChunkOf(result) is { } item && plan.IndexOf(item) is { } boundIndex && sent.Contains(boundIndex) ? boundIndex : (int?)null;
            var named = plan.IndexOf(result) is { } namedIndex && sent.Contains(namedIndex) ? namedIndex : (int?)null;
            var returnedFor = told ? bound : named;
            if (returnedFor is { } counted)
                round.Returned[counted] = round.ReturnedFor(counted) + 1;

            if (told)
                round.BoundResults++;
            else
                round.UnboundResults++;

            var answer = new VisionLedgerAnswerData
            {
                Round = name,
                Bound = told,
                BlenderVersion = IsBlenderVersion(result.BlenderVersion) ? result.BlenderVersion : "",
                ReaderVersion = IsReaderVersion(result.ReaderVersion) ? result.ReaderVersion : ""
            };

            if (named is not { } chunk)
            {
                Reject(round, answer, returnedFor, VisionRunWords.UNKNOWN_TICKET);
                continue;
            }

            // Returned for a task of another chunk (or told for two): no answer to the one it names, and the one
            // it came back for has none from that task.
            if (told && bound != chunk)
            {
                Reject(round, answer, returnedFor, VisionRunWords.OTHER_PACKAGE);
                continue;
            }

            // The node's word that it could not render the chunk: one of Render's words, and no blob.
            if (!string.IsNullOrEmpty(result.Fault))
            {
                if (IsFault(result))
                {
                    answer.Fault = result.Fault;
                    round.Faults.Add(result.Fault);
                    Put(round, chunk, answer);
                }
                else
                {
                    Reject(round, answer, chunk, VisionRunWords.CONTENT);
                }

                continue;
            }

            var (copy, word) = await TakeAsync(result, chunk, answer, plan, context);
            if (copy == null)
            {
                Reject(round, answer, chunk, word!);
                continue;
            }

            Put(round, chunk, answer);
            if (!round.Copies.TryGetValue(chunk, out var copies))
                round.Copies[chunk] = copies = [];
            copies.Add(copy);
        }

        DropOrMarkSurplus(round, surplusIsSuspect);
        return round;
    }

    /// <summary>Whether a text is a Blender version a result may name: empty, or Render's <c>Blender</c> and a version.</summary>
    /// <param name="text">The text.</param>
    /// <returns>True when it is.</returns>
    public static bool IsBlenderVersion(string? text)
    {
        return text is { Length: 0 } || (text != null && BlenderPattern().IsMatch(text));
    }

    /// <summary>Whether a text is an EXR reader a result may name: empty, or <c>TinyEXR.NET</c> and a version.</summary>
    /// <param name="text">The text.</param>
    /// <returns>True when it is.</returns>
    public static bool IsReaderVersion(string? text)
    {
        return text is { Length: 0 } || (text != null && ReaderPattern().IsMatch(text));
    }

    /// <summary>Reads the rows of a taken answer again, from the blob it was taken with.</summary>
    /// <param name="context">The blobs, and what the reading of the run read: the blob is counted there.</param>
    /// <param name="blobId">The annotations blob.</param>
    /// <param name="sha256">Its SHA-256.</param>
    /// <param name="frames">The chunk's frames.</param>
    /// <param name="labelDigest">The package digest the result claims.</param>
    /// <returns>The rows.</returns>
    /// <exception cref="InvalidOperationException">The blob is not what was taken.</exception>
    public static IReadOnlyList<VisionAnnotationRow> ReadRows(VisionIntakeContext context, Guid blobId, string sha256, IReadOnlyList<int> frames, string labelDigest)
    {
        // The settlement reads one chunk after another on the activity's own thread, which waits for nothing else.
        var bytes = VisionBlobFile.ReadAsync(context.Blobs, blobId, context.Reads.Annotations).GetAwaiter().GetResult();
        if (!string.Equals(VisionLabelDigest.Hex(SHA256.HashData(bytes)), sha256, StringComparison.Ordinal))
            throw new InvalidOperationException("the annotations blob of a taken answer is not the one it was taken with");

        var reading = VisionAnnotationsReader.ReadChunk(bytes, frames, labelDigest);
        if (!reading.Taken)
            throw new InvalidOperationException($"the annotations blob of a taken answer no longer holds ({reading.Word})");

        return reading.Rows;
    }

    #endregion

    #region Tools

    private static async Task<(VisionCopy? Copy, string? Word)> TakeAsync(RenderAnnotatedBatchData result, int chunk, VisionLedgerAnswerData answer, VisionPlan plan,
        VisionIntakeContext context)
    {
        // The words of a result are Render's: a version a node made up is no answer.
        if (!IsBlenderVersion(result.BlenderVersion) || !IsReaderVersion(result.ReaderVersion))
            return (null, VisionRunWords.CONTENT);

        // A text that is no SHA-256 names no bytes: nothing is fetched for it.
        if (!VisionLabelDigest.IsSha256(result.ImagesSha256) || !VisionLabelDigest.IsSha256(result.AnnotationsSha256)
            || result.ImagesBlobId == Guid.Empty || result.AnnotationsBlobId == Guid.Empty)
            return (null, VisionRunWords.UNREADABLE);

        if (!VisionLabelDigest.IsSha256(result.LabelDigest))
            return (null, VisionRunWords.CONTENT);

        // The same blob returned twice (a node that answers two tasks with one result's blobs). Two blobs with the
        // same bytes are not told apart from two honest machines whose renders are equal to the byte: both are taken.
        var images = context.Seen.Add(result.ImagesBlobId);
        var annotations = context.Seen.Add(result.AnnotationsBlobId);
        if (!images || !annotations || result.ImagesBlobId == result.AnnotationsBlobId)
            return (null, VisionRunWords.DUPLICATE);

        byte[]? bytes;
        try
        {
            bytes = await VisionBlobFile.ReadAsync(context.Blobs, result.AnnotationsBlobId,
                path => new FileInfo(path).Length > VisionAnnotationsReader.MAX_BLOB_BYTES ? null : context.Reads.Annotations(path));
            if (bytes == null)
                return (null, VisionRunWords.CONTENT);

            if (!string.Equals(VisionLabelDigest.Hex(SHA256.HashData(bytes)), result.AnnotationsSha256, StringComparison.Ordinal))
                return (null, VisionRunWords.UNREADABLE);
        }
        catch (Exception exception) when (IsOfTheResult(exception))
        {
            return (null, VisionRunWords.UNREADABLE);
        }

        var frames = plan.Frames[chunk];
        var reading = VisionAnnotationsReader.ReadChunk(bytes, frames, result.LabelDigest);
        var rowsHold = reading.Taken && reading.Rows.Count == result.Frames && IsOfTheTask(reading.Rows, plan.Chunks[chunk].Options);

        // One pass over the archive: the checker reads it through the pass, which computes the file's SHA-256 from the
        // same bytes. An archive the checker refuses part way, or is not given (its rows do not hold), is read the rest
        // of the way only for its digest, which tells a blob that is not the one the result names (unreadable) from
        // one that is and breaks a rule (content).
        (long Bytes, string Sha256, VisionArchiveCheck? Check)? archive;
        try
        {
            archive = await VisionBlobFile.ReadAsync(context.Blobs, result.ImagesBlobId, path => ReadArchive(path, rowsHold ? reading.Rows : null, context.Reads));
        }
        catch (Exception exception) when (IsOfTheResult(exception))
        {
            return (null, VisionRunWords.UNREADABLE);
        }

        if (archive is not { } held)
            return (null, VisionRunWords.CONTENT);

        if (!string.Equals(held.Sha256, result.ImagesSha256, StringComparison.Ordinal))
            return (null, VisionRunWords.UNREADABLE);

        if (held.Check is not { Holds: true })
            return (null, VisionRunWords.CONTENT);

        answer.LabelDigest = result.LabelDigest;
        answer.ImagesSha256 = result.ImagesSha256;
        var sha256 = result.AnnotationsSha256;
        var labelDigest = result.LabelDigest;
        var annotationsBlobId = result.AnnotationsBlobId;
        return (new VisionCopy(chunk, answer, () => ReadRows(context, annotationsBlobId, sha256, frames, labelDigest))
        {
            ImagesBlobId = result.ImagesBlobId,
            ImagesBytes = held.Bytes,
            AnnotationsBlobId = result.AnnotationsBlobId,
            AnnotationsSha256 = result.AnnotationsSha256
        }, null);
    }

    /// <summary>
    /// One pass over an archive's file: its bytes, its SHA-256 and, when the rows are given, what the checker says of
    /// it. Null for a file larger than an archive may be, which is not read.
    /// </summary>
    private static (long Bytes, string Sha256, VisionArchiveCheck? Check)? ReadArchive(string path, IReadOnlyList<VisionAnnotationRow>? rows, VisionBlobReads reads)
    {
        using var file = File.OpenRead(path);
        if (file.Length > VisionImageArchiveChecker.MAX_BYTES)
            return null;

        using var pass = new VisionArchivePass(file);
        var check = rows == null ? null : VisionImageArchiveChecker.Check(pass, rows);
        var sha256 = pass.Sha256();
        reads.Archive(file.Length, pass.BytesRead);
        return (file.Length, sha256, check);
    }

    /// <summary>Every row of the resolution the task asked for when it asked for one; otherwise every row of the chunk's first row's.</summary>
    private static bool IsOfTheTask(IReadOnlyList<VisionAnnotationRow> rows, RenderOptionsData? options)
    {
        if (rows.Count == 0)
            return false;

        var (width, height) = options is { ResolutionX: > 0, ResolutionY: > 0 } ? (options.ResolutionX, options.ResolutionY) : (rows[0].Width, rows[0].Height);
        return rows.All(row => row.Width == width && row.Height == height);
    }

    private static bool IsFault(RenderAnnotatedBatchData result)
    {
        return RenderAnnotatedFault.All.Contains(result.Fault)
               && result.ImagesBlobId == Guid.Empty && result.AnnotationsBlobId == Guid.Empty
               && string.IsNullOrEmpty(result.ImagesSha256) && string.IsNullOrEmpty(result.AnnotationsSha256)
               && string.IsNullOrEmpty(result.LabelDigest) && result.Frames == 0;
    }

    private static bool IsOfTheResult(Exception exception)
    {
        return exception is not (OutOfMemoryException or InsufficientExecutionStackException or OperationCanceledException);
    }

    private static void Put(VisionRound round, int chunk, VisionLedgerAnswerData answer)
    {
        if (!round.Answers.TryGetValue(chunk, out var answers))
            round.Answers[chunk] = answers = [];

        answers.Add(answer);
    }

    private static void Reject(VisionRound round, VisionLedgerAnswerData answer, int? chunk, string word)
    {
        answer.Refusal = word;
        answer.LabelDigest = "";
        answer.ImagesSha256 = "";
        round.Rejected.Add(word);
        if (chunk is { } index)
            Put(round, index, answer);
    }

    private static void DropOrMarkSurplus(VisionRound round, bool surplusIsSuspect)
    {
        foreach (var (chunk, copies) in round.Copies.Where(pair => pair.Value.Count > round.CopiesAsked).ToList())
        {
            if (surplusIsSuspect)
            {
                round.Surplus.Add(chunk);
                continue;
            }

            // Which of them is the answer cannot be told, so none is.
            foreach (var copy in copies)
            {
                copy.Answer.Refusal = VisionRunWords.SURPLUS;
                copy.Answer.LabelDigest = "";
                copy.Answer.ImagesSha256 = "";
                round.Rejected.Add(VisionRunWords.SURPLUS);
            }

            round.Copies.Remove(chunk);
        }
    }

    [GeneratedRegex(BLENDER_PATTERN, RegexOptions.CultureInvariant)]
    private static partial Regex BlenderPattern();

    [GeneratedRegex(READER_PATTERN, RegexOptions.CultureInvariant)]
    private static partial Regex ReaderPattern();

    #endregion
}
