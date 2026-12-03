using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Fetches a pinned archive into a file: over HTTPS, from the archive's own hosts only
/// (<see cref="ProofProfileOrigins"/>), each redirect looked at before it is followed. The bytes are
/// counted as they come and never pass the pinned size. A broken line is taken up again where it
/// broke, with a range request whose answer must be exactly the rest of a file of the pinned size;
/// what an earlier call left in the file is taken up the same way. Attempts are bounded and spaced
/// (<see cref="ProofProfileFetchPolicy"/>). The whole file is hashed before the fetch returns: a file
/// that is not the pinned archive is deleted, and the fetch fails in words.
/// <para>
/// Cancelled or ended at any point, it leaves in the file the first part of the archive or
/// nothing, and the next fetch goes on from there.
/// </para>
/// </summary>
internal sealed class ProofProfileFetcher : IDisposable
{
    #region Constants

    private const int BUFFER = 1 << 20;
    private const int REDIRECTS = 5;

    #endregion

    #region Fields

    private readonly HttpClient m_client;
    private readonly ProofProfileFetchPolicy m_policy;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a fetcher.
    /// </summary>
    /// <param name="policy">How patient it is; null: the policy of a node.</param>
    public ProofProfileFetcher(ProofProfileFetchPolicy? policy = null)
    {
        m_policy = policy ?? new ProofProfileFetchPolicy();
        m_client = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(30),
            UseCookies = false
        })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        m_client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("OutWit-Proof", ControllerBuildInfo.VERSION));
    }

    #endregion

    #region Functions

    /// <summary>
    /// Fetches an archive, or the rest of it.
    /// </summary>
    /// <param name="archive">The archive.</param>
    /// <param name="file">The file it goes to; what is in it is taken for the archive's first part.</param>
    /// <param name="received">Told the bytes in the file, whenever some came; null: nobody is told.</param>
    /// <param name="token">Cancels the fetch.</param>
    /// <returns>What the fetch took.</returns>
    /// <exception cref="ArgumentNullException">The archive or the file is null.</exception>
    /// <exception cref="ProofProfileException">The archive could not be fetched, is not the pinned one, or the file could not be written.</exception>
    /// <exception cref="OperationCanceledException">The fetch was cancelled.</exception>
    public async Task<ProofProfileFetched> FetchAsync(ProofProfileArchive archive, string file, Action<long>? received, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(file);

        var left = LengthOf(file);
        if (left > archive.Bytes)
        {
            Delete(file);
            left = 0;
        }

        var run = new Run(archive, file, received) { Resumed = left };
        var barren = 0;
        while (LengthOf(file) < archive.Bytes)
        {
            token.ThrowIfCancellationRequested();
            var before = run.Taken;
            run.Attempts++;
            await AttemptAsync(run, token).ConfigureAwait(false);
            if (LengthOf(file) == archive.Bytes)
                break;

            barren = run.Taken - before >= m_policy.Progress ? 0 : barren + 1;
            if (barren >= m_policy.Barren || run.Attempts >= m_policy.Attempts)
            {
                throw new ProofProfileException(ProofProfileFault.Fetch,
                    $"the archive could not be fetched from {Host(archive)}: {run.Failure} (attempt {run.Attempts}, {LengthOf(file)} of {archive.Bytes} bytes are kept for the next)");
            }

            await Task.Delay(Wait(barren, run.Asked), token).ConfigureAwait(false);
        }

        await HoldAsync(archive, file, token).ConfigureAwait(false);
        return new ProofProfileFetched { Bytes = run.Taken, Resumed = run.Resumed, Attempts = run.Attempts };
    }

    /// <summary>Ends the connections.</summary>
    public void Dispose()
    {
        m_client.Dispose();
    }

    #endregion

    #region Tools

    /// <summary>One attempt: what it could bring is in the file, and why it ended before the end is in the run. A final failure is thrown.</summary>
    private async Task AttemptAsync(Run run, CancellationToken token)
    {
        run.Asked = null;
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(token);
        try
        {
            stall.CancelAfter(m_policy.Stall);
            var have = LengthOf(run.File);
            using var answer = await SendAsync(run.Archive, have, stall.Token).ConfigureAwait(false);
            if (Judge(run, answer, ref have))
                await TakeAsync(run, answer, have, stall).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            run.Failure = $"the server was silent for {m_policy.Stall.TotalSeconds:F0} s";
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            run.Failure = exception is HttpRequestException { HttpRequestError: not HttpRequestError.Unknown } request
                ? $"the connection failed ({request.HttpRequestError})"
                : "the connection broke";
        }
    }

    /// <summary>Sends the request for the rest of the archive and follows its redirects, each held to the archive's hosts.</summary>
    private async Task<HttpResponseMessage> SendAsync(ProofProfileArchive archive, long have, CancellationToken token)
    {
        var address = new Uri(archive.Url);
        for (var hop = 0; ; hop++)
        {
            if (archive.Origins.Refusal(address) is { } refusal)
                throw new ProofProfileException(ProofProfileFault.Origin, $"{(hop == 0 ? "the archive's address" : $"{Host(archive)} redirects to an address that")} is refused: {refusal}");

            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            if (have > 0)
                request.Headers.Range = new RangeHeaderValue(have, null);

            var answer = await m_client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (answer.StatusCode is not (HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
                || answer.Headers.Location is not { } next)
                return answer;

            answer.Dispose();
            if (hop >= REDIRECTS)
                throw new ProofProfileException(ProofProfileFault.Origin, $"{Host(archive)} redirects more than {REDIRECTS} times");

            address = next.IsAbsoluteUri ? next : new Uri(address, next);
        }
    }

    /// <summary>
    /// Holds an answer's head to what was asked: the whole archive of the pinned size, or exactly
    /// the rest of it. An answer from the start, to a request for the rest, starts the file over.
    /// </summary>
    private static bool Judge(Run run, HttpResponseMessage answer, ref long have)
    {
        var size = run.Archive.Bytes;
        switch (answer.StatusCode)
        {
            case HttpStatusCode.OK:
                if (answer.Content.Headers.ContentLength is { } length && length != size)
                {
                    run.Failure = $"the server answers with {length} bytes, and the archive has {size}";
                    return false;
                }

                have = 0;
                run.Resumed = 0;
                return true;

            case HttpStatusCode.PartialContent when have > 0:
                var range = answer.Content.Headers.ContentRange;
                if (range is { Unit: "bytes" } && range.From == have && range.To == size - 1 && range.Length == size)
                    return true;

                // What is there cannot be continued by this answer: the next attempt asks for the whole.
                Delete(run.File);
                run.Resumed = 0;
                run.Failure = "the server answers with another part of the file than the one asked for";
                return false;

            case HttpStatusCode.RequestedRangeNotSatisfiable:
                Delete(run.File);
                run.Resumed = 0;
                run.Failure = "the server has no such part of the file";
                return false;

            case HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout or >= HttpStatusCode.InternalServerError:
                run.Asked = answer.Headers.RetryAfter is { } retry ? retry.Delta ?? (retry.Date - DateTimeOffset.UtcNow) : null;
                run.Failure = $"the server answers {(int)answer.StatusCode}";
                return false;

            default:
                throw new ProofProfileException(ProofProfileFault.Fetch, $"the archive could not be fetched: {Host(run.Archive)} answers {(int)answer.StatusCode}");
        }
    }

    /// <summary>Takes an answer's body into the file, up to the archive's size.</summary>
    private async Task TakeAsync(Run run, HttpResponseMessage answer, long have, CancellationTokenSource stall)
    {
        await using var body = await answer.Content.ReadAsStreamAsync(stall.Token).ConfigureAwait(false);
        await using var file = Open(run.File, have);
        var buffer = new byte[BUFFER];
        run.Received?.Invoke(have);
        while (true)
        {
            stall.CancelAfter(m_policy.Stall);
            var read = await body.ReadAsync(buffer, stall.Token).ConfigureAwait(false);
            if (read == 0)
                break;

            run.Taken += read;
            if (read > run.Archive.Bytes - have)
            {
                // More than the archive has: none of it can be trusted to be the archive.
                file.SetLength(0);
                run.Resumed = 0;
                run.Failure = $"the server sends more than the {run.Archive.Bytes} bytes the archive has";
                return;
            }

            try
            {
                file.Write(buffer, 0, read);
            }
            catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
            {
                throw ProofProfileException.Files("the archive could not be written", exception);
            }

            have += read;
            run.Received?.Invoke(have);
        }

        if (have < run.Archive.Bytes)
            run.Failure = $"the server's answer ended after {have} of {run.Archive.Bytes} bytes";
    }

    /// <summary>Holds the whole file to the archive's SHA-256; deletes it when it is another file.</summary>
    private static async Task HoldAsync(ProofProfileArchive archive, string file, CancellationToken token)
    {
        string seen;
        try
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, BUFFER, FileOptions.SequentialScan | FileOptions.Asynchronous);
            seen = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, token).ConfigureAwait(false));
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            throw ProofProfileException.Files("the fetched archive could not be read", exception);
        }

        if (seen == archive.Sha256)
            return;

        Delete(file);
        throw new ProofProfileException(ProofProfileFault.Digest,
            $"what {Host(archive)} gave is not the pinned archive: its SHA-256 is {seen}, the pinned one {archive.Sha256}; it was deleted, and nothing read it");
    }

    private TimeSpan Wait(int barren, TimeSpan? asked)
    {
        var wait = m_policy.Delay * Math.Pow(2, Math.Max(0, barren - 1));
        if (asked is { } longer && longer > wait)
            wait = longer;

        return wait < m_policy.LongestDelay ? wait : m_policy.LongestDelay;
    }

    private static FileStream Open(string file, long have)
    {
        try
        {
            var stream = new FileStream(file, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read, 0);
            stream.SetLength(have);
            stream.Seek(have, SeekOrigin.Begin);
            return stream;
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            throw ProofProfileException.Files("the archive's file could not be opened", exception);
        }
    }

    private static long LengthOf(string file)
    {
        var info = new FileInfo(file);
        return info.Exists ? info.Length : 0;
    }

    private static void Delete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            throw ProofProfileException.Files("a file that is not the archive could not be deleted", exception);
        }
    }

    private static string Host(ProofProfileArchive archive)
    {
        return new Uri(archive.Url).Host;
    }

    #endregion

    #region Types

    /// <summary>What one fetch carries from attempt to attempt.</summary>
    private sealed class Run(ProofProfileArchive archive, string file, Action<long>? received)
    {
        public ProofProfileArchive Archive { get; } = archive;

        public string File { get; } = file;

        public Action<long>? Received { get; } = received;

        public long Taken { get; set; }

        public long Resumed { get; set; }

        public int Attempts { get; set; }

        public string Failure { get; set; } = "";

        public TimeSpan? Asked { get; set; }
    }

    #endregion
}
