using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>What an activity of a run has on the host: the blobs, a folder of its own, the job's cancellation, and the line the person who started the run reads.</summary>
internal sealed class ProofHostCall
{
    #region Constructors

    /// <summary>Makes the call's means.</summary>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="folder">A folder of the call's own, removed with it.</param>
    /// <param name="cancellation">The job's cancellation.</param>
    /// <param name="report">Told the share done of the host's step and what is done, in words; null when the host takes none.</param>
    public ProofHostCall(IWitBlobService blobs, string folder, CancellationToken cancellation = default, Action<double, string>? report = null)
    {
        Blobs = blobs;
        Folder = folder;
        Cancellation = cancellation;
        Reporter = report;
    }

    #endregion

    #region Functions

    /// <summary>Says what is done now.</summary>
    /// <param name="share">The share of the step that is done, 0 to 1.</param>
    /// <param name="stage">What is done, in words.</param>
    public void Report(double share, string stage)
    {
        Reporter?.Invoke(share, stage);
    }

    #endregion

    #region Properties

    /// <summary>The host's blobs.</summary>
    public IWitBlobService Blobs { get; }

    /// <summary>A folder of the call's own.</summary>
    public string Folder { get; }

    /// <summary>The job's cancellation.</summary>
    public CancellationToken Cancellation { get; }

    private Action<double, string>? Reporter { get; }

    #endregion
}
