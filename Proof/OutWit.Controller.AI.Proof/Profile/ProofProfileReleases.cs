using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The official Lean release of a version as GitHub states it: for each platform a node runs on, its archive's
/// address, size and SHA-256, read from GitHub's own description of the release (its API), which names a digest of
/// every asset it holds. Only GitHub's API is asked, over HTTPS, without a redirect, and its answer is read within a
/// bound; an asset without a digest, or at another address than the release's own, is no release a profile takes.
/// </summary>
internal static class ProofProfileReleases
{
    #region Constants

    /// <summary>The time GitHub has to describe a release, whole.</summary>
    public static readonly TimeSpan PATIENCE = TimeSpan.FromMinutes(2);

    /// <summary>Where GitHub describes a release of Lean, by its tag.</summary>
    public const string API = "https://api.github.com/repos/leanprover/lean4/releases/tags/v";

    /// <summary>Where a release's assets are downloaded from.</summary>
    public const string DOWNLOADS = "https://github.com/leanprover/lean4/releases/download/v";

    /// <summary>The most bytes of GitHub's answer read: a release's description is tens of kilobytes.</summary>
    public const int MOST_BYTES = 4 << 20;

    private const string DIGEST = "sha256:";

    private static readonly ProofProfileOrigins API_HOST = new(["api.github.com"]);

    /// <summary>The asset of each platform, by the release's own name for it.</summary>
    private static readonly (string Platform, string Asset)[] ASSETS =
    [
        (ProofDocumentWords.WIN_X64, "windows"), (ProofDocumentWords.LINUX_X64, "linux"), (ProofDocumentWords.OSX_ARM64, "darwin_aarch64")
    ];

    #endregion

    #region Functions

    /// <summary>
    /// The archives of a release, one for each platform, in the platforms' order.
    /// </summary>
    /// <param name="version">The Lean version.</param>
    /// <param name="client">What GitHub is asked with: it must not follow redirects.</param>
    /// <param name="address">Where the release is described; null: GitHub's API.</param>
    /// <param name="token">Cancels the request.</param>
    /// <param name="patience">The time the whole answer has; null: <see cref="PATIENCE"/>.</param>
    /// <returns>The archives.</returns>
    /// <exception cref="ProofProfileException">GitHub did not describe the release, or the description lacks an archive or its digest.</exception>
    /// <exception cref="OperationCanceledException">The request was cancelled.</exception>
    public static async Task<List<ProofProfileArchiveData>> ArchivesAsync(string version, HttpClient client, string? address, CancellationToken token, TimeSpan? patience = null)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(client);

        var uri = new Uri(address ?? API + version);
        if (address == null && API_HOST.Refusal(uri) is { } refusal)
            throw new ProofProfileException(ProofProfileFault.Origin, "the release's description is not asked for: " + refusal);

        byte[] body;

        // The client's own time ends with the headers: the body is held to a time here.
        using var end = CancellationTokenSource.CreateLinkedTokenSource(token);
        end.CancelAfter(patience ?? PATIENCE);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            using var answer = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, end.Token).ConfigureAwait(false);
            if (answer.StatusCode != HttpStatusCode.OK)
                throw new ProofProfileException(ProofProfileFault.Fetch, $"GitHub answers {(int)answer.StatusCode} for the release of Lean {version}");

            body = await Read(answer, end.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException || (exception is OperationCanceledException && !token.IsCancellationRequested))
        {
            // It did not answer, or not whole, or not in its time: a download that failed, and no cancel of the job.
            throw new ProofProfileException(ProofProfileFault.Fetch, $"GitHub could not be asked for the release of Lean {version}");
        }

        return Parse(version, body);
    }

    /// <summary>
    /// Reads the archives from GitHub's description of a release.
    /// </summary>
    /// <param name="version">The Lean version.</param>
    /// <param name="body">The description, as GitHub gave it.</param>
    /// <returns>The archives, one for each platform, in the platforms' order.</returns>
    /// <exception cref="ProofProfileException">The description lacks an archive, its size or its digest, or names another address.</exception>
    public static List<ProofProfileArchiveData> Parse(string version, byte[] body)
    {
        ArgumentNullException.ThrowIfNull(body);

        try
        {
            using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 16 });
            var root = document.RootElement;
            var assets = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("assets", out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().ToList() : [];
            var archives = new List<ProofProfileArchiveData>();
            foreach (var (platform, name) in ASSETS)
            {
                var file = $"lean-{version}-{name}.tar.zst";
                var asset = assets.Where(entry => Text(entry, "name") == file).ToList();
                var url = DOWNLOADS + version + "/" + file;
                if (asset.Count != 1 || Text(asset[0], "browser_download_url") != url || Text(asset[0], "digest") is not { } digest
                    || !digest.StartsWith(DIGEST, StringComparison.Ordinal) || !ProofPackageCodec.IsDigest(digest[DIGEST.Length..])
                    || !asset[0].TryGetProperty("size", out var size) || !size.TryGetInt64(out var bytes) || bytes < 1)
                    throw new ProofProfileException(ProofProfileFault.Digest, $"GitHub states no archive {file} with its size and SHA-256 for the release of Lean {version}");

                archives.Add(new ProofProfileArchiveData { Platform = platform, Url = url, Sha256 = digest[DIGEST.Length..], Bytes = bytes });
            }

            return archives;
        }
        catch (JsonException)
        {
            throw new ProofProfileException(ProofProfileFault.Fetch, $"GitHub's description of the release of Lean {version} cannot be read");
        }
    }

    /// <summary>A client that asks GitHub's API: no redirect, no cookie, a name of its own.</summary>
    /// <returns>The client, the caller's to dispose.</returns>
    public static HttpClient Client()
    {
        var client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(60) })
        {
            Timeout = TimeSpan.FromMinutes(2)
        };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("OutWit-Proof", ControllerBuildInfo.VERSION));
        return client;
    }

    #endregion

    #region Tools

    private static async Task<byte[]> Read(HttpResponseMessage answer, CancellationToken token)
    {
        await using var stream = await answer.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[1 << 16];
        int read;
        while ((read = await stream.ReadAsync(chunk, token).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MOST_BYTES)
                throw new ProofProfileException(ProofProfileFault.Fetch, "GitHub's description of the release is larger than a release's");

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static string? Text(JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    #endregion
}
