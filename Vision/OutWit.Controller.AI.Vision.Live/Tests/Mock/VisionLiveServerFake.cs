using OutWit.Cloud.SDK.Blobs;
using OutWit.Controller.AI.Vision.Live.Server;

namespace OutWit.Controller.AI.Vision.Live.Tests.Mock;

/// <summary>
/// A server in memory: blobs are files of a folder of the test's, a submitted script becomes a job that has ended, whose
/// variables hand out what a run of the controller's scripts hands out (blob ids, never data). What the tool sent and
/// fetched is kept for the tests to read.
/// </summary>
internal sealed class VisionLiveServerFake : IVisionLiveServer
{
    #region Fields

    private readonly Dictionary<Guid, string> m_blobs = [];

    private readonly string m_folder;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the server.
    /// </summary>
    /// <param name="run">The folder of a run whose documents, COCO files and archives the job hands out.</param>
    public VisionLiveServerFake(string run)
    {
        m_folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "server", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(m_folder);
        Run = run;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Puts a file on the server as a blob.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>The blob's id.</returns>
    public Guid Put(string path)
    {
        var id = Guid.NewGuid();
        var stored = Path.Combine(m_folder, id.ToString("N"));
        File.Copy(path, stored);
        m_blobs[id] = stored;
        return id;
    }

    #endregion

    #region IVisionLiveServer

    /// <inheritdoc />
    public Task<Guid> UploadAsync(string path, IProgress<WitTransferProgress>? progress, CancellationToken ct)
    {
        Uploaded.Add(Path.GetFileName(path));
        return Task.FromResult(Put(path));
    }

    /// <inheritdoc />
    public Task<IVisionLiveJob> SubmitAsync(string script, IReadOnlyList<object?> parameters, CancellationToken ct)
    {
        Submitted.Add((script, parameters));
        var job = new VisionLiveJobFake(this, script, Run);
        foreach (var (variable, value) in Variables)
            job.Set(variable, value);
        return Task.FromResult<IVisionLiveJob>(job);
    }

    /// <inheritdoc />
    public Task<IVisionLiveJob> OpenAsync(Guid id, CancellationToken ct)
    {
        return Task.FromResult<IVisionLiveJob>(new VisionLiveJobFake(this, OpenedScript, Run));
    }

    /// <inheritdoc />
    public Task DownloadAsync(Guid blob, string path, IProgress<WitTransferProgress>? progress, CancellationToken ct)
    {
        Downloaded.Add(blob);
        File.Copy(m_blobs[blob], path, overwrite: true);
        return Task.CompletedTask;
    }

    #endregion

    #region Properties

    /// <summary>The run the jobs hand out.</summary>
    public string Run { get; }

    /// <summary>The script a job opened by its id runs.</summary>
    public string OpenedScript { get; set; } = "VisionDataset";

    /// <summary>The variables a submitted job has beside a run's.</summary>
    public Dictionary<string, object?> Variables { get; } = new(StringComparer.Ordinal);

    /// <summary>The files uploaded, by name.</summary>
    public List<string> Uploaded { get; } = [];

    /// <summary>The scripts submitted, with their parameters.</summary>
    public List<(string Script, IReadOnlyList<object?> Parameters)> Submitted { get; } = [];

    /// <summary>The blobs downloaded.</summary>
    public List<Guid> Downloaded { get; } = [];

    #endregion
}
