using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>What the settlement of a run is given (<see cref="VisionSettlement.Settle"/>): its plan and its four rounds as the host read them, the sampling rate the main fan-out ran under, and what the ledger says of the run.</summary>
internal sealed class VisionRunInput
{
    #region Properties

    /// <summary>The run's chunks.</summary>
    public required VisionPlan Plan { get; init; }

    /// <summary>The main fan-out.</summary>
    public required VisionRound Main { get; init; }

    /// <summary>The repair round.</summary>
    public required VisionRound Repair { get; init; }

    /// <summary>The recheck round: empty when it sent nothing.</summary>
    public required VisionRound Recheck { get; init; }

    /// <summary>The dispute round.</summary>
    public required VisionRound Dispute { get; init; }

    /// <summary>The sampling rate the main fan-out ran under.</summary>
    public required double Rate { get; init; }

    /// <summary>The Cycles samples the template's inventory sets; null when the run did not read it.</summary>
    public int? SceneSamples { get; init; }

    /// <summary>The manifest, as read.</summary>
    public required VisionManifestData Manifest { get; init; }

    /// <summary>The options as the run used them.</summary>
    public required VisionOptionsData Options { get; init; }

    /// <summary>The Render options the run sent.</summary>
    public required RenderOptionsData RenderOptions { get; init; }

    /// <summary>The versions the server ran with.</summary>
    public required VisionLedgerVersionsData Versions { get; init; }

    /// <summary>The SHA-256 of the template's packed <c>.blend</c>.</summary>
    public required string TemplateSha256 { get; init; }

    /// <summary>The SHA-256 of the manifest's bytes.</summary>
    public required string ManifestSha256 { get; init; }

    #endregion
}
