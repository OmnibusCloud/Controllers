using System.Text.Json.Nodes;
using OutWit.Controller.AI.Vision.Live.Server;
using OutWit.Controller.AI.Vision.Model;

namespace OutWit.Controller.AI.Vision.Live.Tests.Mock;

/// <summary>
/// A job of the server in memory that has ended: its variables are a run's, every one a blob id put on the server when
/// the job is made (the dataset a collection of them, as the controller's <c>Vision.Assemble</c> hands it out).
/// </summary>
internal sealed class VisionLiveJobFake : IVisionLiveJob
{
    #region Fields

    private readonly Dictionary<string, object?> m_variables = new(StringComparer.Ordinal);

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the job.
    /// </summary>
    /// <param name="server">The server its blobs are put on.</param>
    /// <param name="script">The script it runs.</param>
    /// <param name="run">The folder of the run it hands out.</param>
    public VisionLiveJobFake(VisionLiveServerFake server, string script, string run)
    {
        Script = script;
        var dataset = new List<Guid?> { server.Put(Path.Combine(run, VisionDocumentWords.DATASET_FILE)) };
        foreach (var shard in JsonNode.Parse(File.ReadAllText(Path.Combine(run, VisionDocumentWords.DATASET_FILE)))!["shards"]!.AsArray())
        {
            var archive = Path.Combine(run, shard!["images_file"]!.GetValue<string>());
            dataset.Add(File.Exists(archive) ? server.Put(archive) : server.Put(Path.Combine(run, VisionDocumentWords.DATASET_FILE)));
            dataset.Add(server.Put(Path.Combine(run, shard["annotations_file"]!.GetValue<string>())));
        }

        m_variables["dataset"] = dataset;
        m_variables["samples"] = (Guid?)server.Put(Path.Combine(run, VisionDocumentWords.SAMPLES_FILE));
        m_variables["report"] = (Guid?)server.Put(Path.Combine(run, VisionDocumentWords.REPORT_FILE));
        m_variables["integrity"] = (Guid?)server.Put(Path.Combine(run, VisionDocumentWords.INTEGRITY_FILE));
        m_variables["provenance"] = (Guid?)server.Put(Path.Combine(run, VisionDocumentWords.PROVENANCE_FILE));
    }

    #endregion

    #region Functions

    /// <summary>
    /// Sets a variable of the job.
    /// </summary>
    /// <param name="variable">Its name.</param>
    /// <param name="value">Its value.</param>
    public void Set(string variable, object? value)
    {
        m_variables[variable] = value;
    }

    #endregion

    #region IVisionLiveJob

    /// <inheritdoc />
    public Task<VisionLiveJobEnd> WaitAsync(IProgress<double>? progress, CancellationToken ct)
    {
        progress?.Report(0.5);
        progress?.Report(1.0);
        return Task.FromResult(new VisionLiveJobEnd(Completed, Completed ? "Completed" : "Failed", Completed ? null : "the run failed", TimeSpan.FromSeconds(3)));
    }

    /// <inheritdoc />
    public Task<T?> ResultAsync<T>(string variable, CancellationToken ct)
    {
        return Task.FromResult(m_variables.TryGetValue(variable, out var value) && value is T typed ? typed : default);
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public Guid Id { get; } = Guid.NewGuid();

    /// <inheritdoc />
    public string Script { get; }

    /// <summary>Whether the job completed.</summary>
    public bool Completed { get; set; } = true;

    #endregion
}
