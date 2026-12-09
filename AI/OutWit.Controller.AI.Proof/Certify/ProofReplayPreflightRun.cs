using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>What a replay's preflight came to, and what it read: a run begins from these when the preflight lets it.</summary>
internal sealed class ProofReplayPreflightRun
{
    #region Properties

    /// <summary>The preflight, as the job document says it.</summary>
    public required ProofReplayPreflightData Data { get; init; }

    /// <summary>The manifest; null when it could not be read.</summary>
    public ProofReplayManifestData? Manifest { get; init; }

    /// <summary>The challenge; null when it could not be read.</summary>
    public ProofChallengeData? Challenge { get; init; }

    /// <summary>The options, back in range and as a run uses them.</summary>
    public required ProofReplayOptionsData Options { get; init; }

    /// <summary>The export's first line (export form); null when it was not read.</summary>
    public ProofExportMetaData? Meta { get; init; }

    /// <summary>The project blob's size.</summary>
    public long ProjectBytes { get; init; }

    /// <summary>The project blob's SHA-256.</summary>
    public string ProjectSha256 { get; init; } = "";

    #endregion
}
