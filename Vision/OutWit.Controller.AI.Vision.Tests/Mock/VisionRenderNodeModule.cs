using Microsoft.Extensions.DependencyInjection;
using OutWit.Common.Plugins.Abstractions;
using OutWit.Common.Plugins.Abstractions.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// The rig's stand-in for Render on a node: a node module named Render, loaded by the engine's own plugin loader from a
/// folder of the rig (<see cref="VisionRigModules"/>), whose <c>Render.FrameBatch.Annotated</c> writes its blobs from
/// fixture rows and fixture PNGs (<see cref="VisionRenderNodeAdapter{TActivity}"/>), so that no Blender is needed. It
/// serves Render's own activity type, which the host's real Render module compiled the script into: the type is found
/// among the loaded assemblies, the host's Render being loaded before the nodes. The host never sees this module.
/// </summary>
[WitPluginManifest("Render", Version = "1.24.0")]
public sealed class VisionRenderNodeModule : WitPluginBase, IWitControllerNode
{
    #region Constants

    /// <summary>The activity the stand-in serves, by its full name in Render's assembly.</summary>
    public const string ACTIVITY = "OutWit.Controller.Render.Activities.WitActivityRenderFrameBatchAnnotated";

    private const string RENDER = "OutWit.Controller.Render";

    #endregion

    #region WitPluginBase

    /// <summary>Registers the stand-in of <c>Render.FrameBatch.Annotated</c> for Render's own activity type.</summary>
    /// <param name="services">The node's service collection.</param>
    public override void Initialize(IServiceCollection services)
    {
        var activity = AppDomain.CurrentDomain.GetAssemblies()
                           .Where(assembly => assembly.GetName().Name == RENDER)
                           .Select(assembly => assembly.GetType(ACTIVITY, throwOnError: false))
                           .FirstOrDefault(type => type != null)
                       ?? throw new InvalidOperationException("Render's activity is not loaded: the host's Render module loads before the rig's nodes.");

        services.AddSingleton(typeof(VisionRenderNodeAdapter<>).MakeGenericType(activity));
        Initialized = true;
    }

    #endregion

    #region Properties

    /// <summary>Whether a node loaded the stand-in from this very assembly: the rig's scenario is static, and seen only from here.</summary>
    public static bool Initialized { get; private set; }

    #endregion
}
