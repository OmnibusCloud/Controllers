using Microsoft.Extensions.DependencyInjection;
using OutWit.Common.Plugins.Abstractions;
using OutWit.Common.Plugins.Abstractions.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof;

/// <summary>
/// The Proof controller: Lean 4 proofs checked on the machines of one trust domain. This version
/// holds the Lean side of a check (the controller's own Lean module, one assembled item run by a
/// fresh Lean process under caps on its whole process tree, and the verdict read from what Lean
/// said) as internal code. It registers no activity yet.
/// </summary>
[WitPluginManifest(ControllerBuildInfo.NAME, Version = ControllerBuildInfo.VERSION)]
public sealed class WitControllerProofModule : WitPluginBase, IWitControllerNode, IWitControllerHost
{
    #region WitPluginBase

    /// <summary>Registers nothing: the controller has no activity yet.</summary>
    /// <param name="services">The service collection of the engine host or node.</param>
    public override void Initialize(IServiceCollection services)
    {
    }

    #endregion
}
