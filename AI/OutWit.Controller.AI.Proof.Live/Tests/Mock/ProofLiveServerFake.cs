using OutWit.Cloud.SDK.Blobs;
using OutWit.Controller.AI.Proof.Live.Server;

namespace OutWit.Controller.AI.Proof.Live.Tests.Mock;

/// <summary>
/// A server in memory: an upload keeps the file's name under a new blob, a script's job holds the
/// variables a test gave for that script (a document's variable names a blob that downloads the
/// file a test gave), and a download copies that file.
/// </summary>
internal sealed class ProofLiveServerFake : IProofLiveServer
{
    #region Fields

    private readonly Dictionary<Guid, string> m_blobs = [];
    private readonly Dictionary<string, Dictionary<string, object?>> m_variables = new(StringComparer.Ordinal);

    #endregion

    #region Functions

    /// <summary>
    /// Gives a script's jobs a variable.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <param name="variable">The variable.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The server.</returns>
    public ProofLiveServerFake With(string script, string variable, object? value)
    {
        if (!m_variables.TryGetValue(script, out var variables))
            m_variables[script] = variables = new Dictionary<string, object?>(StringComparer.Ordinal);

        variables[variable] = value;
        return this;
    }

    /// <summary>
    /// Gives a script's jobs a document: its variable names a blob that downloads the file.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <param name="variable">The document's variable.</param>
    /// <param name="path">The file.</param>
    /// <returns>The server.</returns>
    public ProofLiveServerFake WithDocument(string script, string variable, string path)
    {
        var blob = Guid.NewGuid();
        m_blobs[blob] = path;
        return With(script, variable, (Guid?)blob);
    }

    #endregion

    #region IProofLiveServer

    /// <inheritdoc/>
    public Task<Guid> UploadAsync(string path, IProgress<WitTransferProgress>? progress, CancellationToken ct)
    {
        var blob = Guid.NewGuid();
        m_blobs[blob] = path;
        Uploaded.Add(Path.GetFileName(path));
        return Task.FromResult(blob);
    }

    /// <inheritdoc/>
    public Task<IProofLiveJob> SubmitAsync(string script, IReadOnlyList<object?> parameters, CancellationToken ct)
    {
        var job = new ProofLiveJobFake(script, parameters, m_variables.GetValueOrDefault(script) ?? [], End);
        Jobs.Add(job);
        return Task.FromResult<IProofLiveJob>(job);
    }

    /// <inheritdoc/>
    public Task<IProofLiveJob> OpenAsync(Guid id, CancellationToken ct)
    {
        return Task.FromResult<IProofLiveJob>(Jobs.Single(job => job.Id == id));
    }

    /// <inheritdoc/>
    public Task DownloadAsync(Guid blob, string path, IProgress<WitTransferProgress>? progress, CancellationToken ct)
    {
        File.Copy(m_blobs[blob], path, overwrite: true);
        return Task.CompletedTask;
    }

    #endregion

    #region Properties

    /// <summary>How every job ends.</summary>
    public ProofLiveJobEnd End { get; set; } = new(true, "Completed", null, TimeSpan.FromSeconds(1));

    /// <summary>The names of the files uploaded, in order.</summary>
    public List<string> Uploaded { get; } = [];

    /// <summary>The jobs submitted, in order.</summary>
    public List<ProofLiveJobFake> Jobs { get; } = [];

    #endregion
}
