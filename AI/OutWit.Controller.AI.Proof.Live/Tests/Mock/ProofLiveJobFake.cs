using OutWit.Controller.AI.Proof.Live.Server;

namespace OutWit.Controller.AI.Proof.Live.Tests.Mock;

/// <summary>A job in memory: it ends as it is told, and its variables hold what it is given.</summary>
internal sealed class ProofLiveJobFake : IProofLiveJob
{
    #region Constructors

    /// <summary>
    /// Makes a job.
    /// </summary>
    /// <param name="script">The script it runs.</param>
    /// <param name="parameters">What it was given.</param>
    /// <param name="variables">Its variables, by name.</param>
    /// <param name="end">How it ends.</param>
    public ProofLiveJobFake(string script, IReadOnlyList<object?> parameters, IReadOnlyDictionary<string, object?> variables, ProofLiveJobEnd end)
    {
        Script = script;
        Parameters = parameters;
        Variables = variables;
        End = end;
    }

    #endregion

    #region IProofLiveJob

    /// <inheritdoc/>
    public Task<ProofLiveJobEnd> WaitAsync(IProgress<double>? progress, CancellationToken ct)
    {
        progress?.Report(0.5);
        progress?.Report(1);
        return Task.FromResult(End);
    }

    /// <inheritdoc/>
    public Task<T?> ResultAsync<T>(string variable, CancellationToken ct)
    {
        return Task.FromResult(Variables.TryGetValue(variable, out var value) && value is T typed ? typed : default);
    }

    #endregion

    #region Properties

    /// <inheritdoc/>
    public Guid Id { get; } = Guid.NewGuid();

    /// <inheritdoc/>
    public string Script { get; }

    /// <summary>What the job was given.</summary>
    public IReadOnlyList<object?> Parameters { get; }

    /// <summary>Its variables.</summary>
    public IReadOnlyDictionary<string, object?> Variables { get; }

    /// <summary>How it ends.</summary>
    public ProofLiveJobEnd End { get; }

    #endregion
}
