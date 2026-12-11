using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OutWit.Common.Plugins.Abstractions;
using OutWit.Common.Plugins.Abstractions.Attributes;
using OutWit.Controller.Render.Adapters;
using OutWit.Controller.Render.Activities;
using OutWit.Controller.Render.Utils;
using OutWit.Controller.Render.Variables;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render;

/// <summary>
/// WitEngine controller module for distributed rendering via Blender CLI.
/// Provides activities for splitting render jobs, rendering frames/tiles, and collecting results.
/// </summary>
[WitPluginManifest(ControllerBuildInfo.NAME, Version = ControllerBuildInfo.VERSION)]
[WitPluginDependency("Variables", MinimumVersion = "1.0.0")]
// NB: Grid is also a runtime dependency of this controller's bundled scripts
// (every multi-frame Render script uses Grid.ForEach to dispatch Render.Frame),
// declared in the csproj as <ControllerDependency Include="Grid"> so the
// manifest emits it for consumer-side NuGet / asset resolution. It is
// intentionally NOT added here as a [WitPluginDependency] because that
// attribute is enforced uniformly on both host- and node-side plugin loaders,
// and Grid is host-only (IWitControllerHost only). Declaring it would cause
// WitEngineNodeSdk to fail validation: it can't find a node-side Grid plugin
// since Grid doesn't implement IWitControllerNode. The host-side WitEngineSdk
// resolves Grid via script parsing (Grid.ForEach activity lookup) at job
// compile time, not via plugin-dependency attribute.
public class WitControllerRenderModule : WitPluginBase, IWitControllerNode, IWitControllerHost
{
    #region Initialization

    public override void Initialize(IServiceCollection services)
    {
        // Register a no-op IWitBlobService if none is provided by the host.
        services.TryAddSingleton<IWitBlobService, NullBlobService>();

        // Temp storage: the host (cloud client) registers an IWitTempStorage rooted
        // at the operator-configured temp directory. When absent (host-side engine,
        // tests), fall back to the system temp directory so behaviour is unchanged.
        services.TryAddSingleton<IWitTempStorage>(_ => new WitTempStorageDefault(Path.GetTempPath()));

        // Activities
        services.AddActivityAdapter<WitActivityRenderSplit, WitActivityAdapterRenderSplit>();
        services.AddActivityAdapter<WitActivityRenderSplitTiles, WitActivityAdapterRenderSplitTiles>();
        services.AddActivityAdapter<WitActivityRenderSplitBatched, WitActivityAdapterRenderSplitBatched>();
        services.AddActivityAdapter<WitActivityRenderSplitTilesBatched, WitActivityAdapterRenderSplitTilesBatched>();
        services.AddActivityAdapter<WitActivityRenderFrame, WitActivityAdapterRenderFrame>();
        services.AddActivityAdapter<WitActivityRenderFrameCycles, WitActivityAdapterRenderFrameCycles>();
        services.AddActivityAdapter<WitActivityRenderFrameEevee, WitActivityAdapterRenderFrameEevee>();
        services.AddActivityAdapter<WitActivityRenderFrameGreasePencil, WitActivityAdapterRenderFrameGreasePencil>();
        services.AddActivityAdapter<WitActivityRenderFrameBatch, WitActivityAdapterRenderFrameBatch>();
        services.AddActivityAdapter<WitActivityRenderFrameBatchCycles, WitActivityAdapterRenderFrameBatchCycles>();
        services.AddActivityAdapter<WitActivityRenderFrameBatchEevee, WitActivityAdapterRenderFrameBatchEevee>();
        services.AddActivityAdapter<WitActivityRenderFrameBatchGreasePencil, WitActivityAdapterRenderFrameBatchGreasePencil>();
        services.AddActivityAdapter<WitActivityRenderFrameBatchAnnotated, WitActivityAdapterRenderFrameBatchAnnotated>();
        services.AddActivityAdapter<WitActivityRenderCollect, WitActivityAdapterRenderCollect>();
        services.AddActivityAdapter<WitActivityRenderCollectStill, WitActivityAdapterRenderCollectStill>();
        services.AddActivityAdapter<WitActivityRenderCollectTiles, WitActivityAdapterRenderCollectTiles>();
        services.AddActivityAdapter<WitActivityRenderBuildBlend, WitActivityAdapterRenderBuildBlend>();
        services.AddActivityAdapter<WitActivityRenderBuildBlendFromRefs, WitActivityAdapterRenderBuildBlendFromRefs>();
        services.AddActivityAdapter<WitActivityRenderEncodeVideo, WitActivityAdapterRenderEncodeVideo>();
        services.AddActivityAdapter<WitActivityRenderBlenderVersion, WitActivityAdapterRenderBlenderVersion>();
        services.AddActivityAdapter<WitActivityRenderPreflight, WitActivityAdapterRenderPreflight>();
        services.AddActivityAdapter<WitActivityRenderPreflightFrames, WitActivityAdapterRenderPreflightFrames>();
        services.AddActivityAdapter<WitActivityRenderPreflightStillTiled, WitActivityAdapterRenderPreflightStillTiled>();
        services.AddActivityAdapter<WitActivityRenderPreflightVideo, WitActivityAdapterRenderPreflightVideo>();
        services.AddActivityAdapter<WitActivityRenderRuntimeDiagnostics, WitActivityAdapterRenderRuntimeDiagnostics>();
        services.AddActivityAdapter<WitActivityRenderValidateBlend, WitActivityAdapterRenderValidateBlend>();
        services.AddActivityAdapter<WitActivityRenderBakeSimulation, WitActivityAdapterRenderBakeSimulation>();

        // Variables
        services.AddVariable<WitVariableRenderOptions>();
        services.AddVariable<WitVariableRenderBakeOptions>();
        services.AddVariable<WitVariableTileOptions>();
        services.AddVariable<WitVariableVideoOptions>();
        services.AddVariable<WitVariableRenderScene>();
        services.AddVariable<WitVariableRenderSceneRef>();
        services.AddVariable<WitVariableRenderTask>();
        services.AddVariable<WitVariableRenderResult>();
        services.AddVariable<WitVariableRenderTaskBatch>();
        services.AddVariable<WitVariableRenderResultBatch>();
        services.AddVariable<WitVariableRenderAnnotatedBatch>();
        services.AddVariable<WitVariableRenderPreflight>();
        services.AddVariable<WitVariableRenderPreflightFrames>();
        services.AddVariable<WitVariableRenderPreflightStillTiled>();
        services.AddVariable<WitVariableRenderPreflightVideo>();
        services.AddVariable<WitVariableRenderRuntimeDiagnostics>();
        services.AddCollection<WitVariableRenderTaskCollection>();
        services.AddCollection<WitVariableRenderResultCollection>();
        services.AddCollection<WitVariableRenderTaskBatchCollection>();
        services.AddCollection<WitVariableRenderResultBatchCollection>();
        services.AddCollection<WitVariableRenderAnnotatedBatchCollection>();
    }

    #endregion
}
