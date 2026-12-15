using Microsoft.Extensions.DependencyInjection;
using OutWit.Common.Plugins.Abstractions;
using OutWit.Common.Plugins.Abstractions.Attributes;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Adapters;
using OutWit.Controller.AI.Vision.Variables;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision;

/// <summary>
/// The Vision controller: labelled synthetic image datasets from a Blender template whose randomisation
/// is driven by the frame number. Render renders and labels each chunk of frames on a node
/// (<c>Render.FrameBatch.Annotated</c>); Vision runs on the host only. It says what a template, its
/// manifest and a run's options come to before anything is rendered (<c>Vision.Preflight</c>), makes the
/// Render options a run sends (<c>Vision.RenderOptions</c>), sends again the chunks that came back without
/// an answer or short of their copies (<c>Vision.Repairs</c>) and the chunks whose copies disagree
/// (<c>Vision.Disputes</c>), reads, refuses and settles every answer (<c>Vision.Settle</c>), assembles the
/// dataset (<c>Vision.Assemble</c>) and writes the run's documents.
/// </summary>
[WitPluginManifest(ControllerBuildInfo.NAME, Version = ControllerBuildInfo.VERSION)]
[WitPluginDependency("Variables", MinimumVersion = "1.0.0")]
[WitPluginDependency("Render", MinimumVersion = "1.24.0")]
public sealed class WitControllerVisionModule : WitPluginBase, IWitControllerHost
{
    #region WitPluginBase

    /// <summary>Registers the Vision variables, collections and activity adapters.</summary>
    /// <param name="services">The service collection of the engine host.</param>
    public override void Initialize(IServiceCollection services)
    {
        services.AddVariable<WitVariableVisionOptions>();
        services.AddVariable<WitVariableVisionPreflight>();

        services.AddCollection<WitVariableVisionAnswerCollection>();

        services.AddActivityAdapter<WitActivityVisionPreflight, WitActivityAdapterVisionPreflight>();
        services.AddActivityAdapter<WitActivityVisionPreview, WitActivityAdapterVisionPreview>();
        services.AddActivityAdapter<WitActivityVisionRenderOptions, WitActivityAdapterVisionRenderOptions>();
        services.AddActivityAdapter<WitActivityVisionFirstFrame, WitActivityAdapterVisionFirstFrame>();
        services.AddActivityAdapter<WitActivityVisionLastFrame, WitActivityAdapterVisionLastFrame>();
        services.AddActivityAdapter<WitActivityVisionSamplingRate, WitActivityAdapterVisionSamplingRate>();
        services.AddActivityAdapter<WitActivityVisionRepairs, WitActivityAdapterVisionRepairs>();
        services.AddActivityAdapter<WitActivityVisionRechecks, WitActivityAdapterVisionRechecks>();
        services.AddActivityAdapter<WitActivityVisionDisputes, WitActivityAdapterVisionDisputes>();
        services.AddActivityAdapter<WitActivityVisionSettle, WitActivityAdapterVisionSettle>();
        services.AddActivityAdapter<WitActivityVisionAssemble, WitActivityAdapterVisionAssemble>();
        services.AddActivityAdapter<WitActivityVisionSamples, WitActivityAdapterVisionSamples>();
        services.AddActivityAdapter<WitActivityVisionReport, WitActivityAdapterVisionReport>();
        services.AddActivityAdapter<WitActivityVisionIntegrity, WitActivityAdapterVisionIntegrity>();
        services.AddActivityAdapter<WitActivityVisionProvenance, WitActivityAdapterVisionProvenance>();
        services.AddActivityAdapter<WitActivityVisionForget, WitActivityAdapterVisionForget>();
        services.AddActivityAdapter<WitActivityVisionCapabilities, WitActivityAdapterVisionCapabilities>();
    }

    #endregion
}
