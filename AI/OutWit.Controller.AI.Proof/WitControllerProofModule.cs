using Microsoft.Extensions.DependencyInjection;
using OutWit.Common.Plugins.Abstractions;
using OutWit.Common.Plugins.Abstractions.Attributes;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Variables;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof;

/// <summary>
/// The Proof controller: Lean 4 proofs checked on the machines of one trust domain. On a node it checks
/// packages of items against their challenges (<c>Proof.CheckBatch</c>: a reference to a blob of items in, a
/// reference to a blob of rows out, the accepted ones' exports as blobs of their own), exports the
/// challenges alone (<c>Proof.ChallengeExport</c>), confirms exports made by other machines with the
/// toolchain's comparator (<c>Proof.ConfirmBatch</c>), runs a copy of either verification of a replay's full
/// stage on an export (<c>Proof.Compare</c>: the comparator, <c>Proof.Kernel</c>: nanoda), makes the pinned
/// profile ready ahead of a run (<c>Proof.PrepareProfile</c>), says what it carries
/// (<c>Proof.RuntimeDiagnostics</c>), and measures the node for the allocator. Of a project's compiled form a node
/// makes a revision's replay profile with Mathlib's own tool (<c>Proof.MakeProfile</c>), takes one by its document
/// (<c>Proof.PrepareProfile</c>), exports the compiled files and checks the export's statement without a kernel
/// (<c>Proof.ExportCompiled</c>), and replays its modules one process a module (<c>Proof.ReplayModules</c>). On the
/// host it says what an item set comes to before a run (<c>Proof.Preflight</c>), plans the preparation of a pool
/// (<c>Proof.PlanPreparations</c>), writes what the controller can do as a document (<c>Proof.Capabilities</c>),
/// and runs a <c>check</c>: it makes the packages of each fan-out (<c>Proof.Split</c>, <c>Proof.Plan</c>), takes
/// in what came back (<c>Proof.Take</c>), settles the run and hands out its documents (<c>Proof.Settle</c>,
/// <c>Proof.Collect</c>). The host's side of a <c>replay</c> is not in this version.
/// </summary>
[WitPluginManifest(ControllerBuildInfo.NAME, Version = ControllerBuildInfo.VERSION)]
[WitPluginDependency("Variables", MinimumVersion = "1.0.0")]
public sealed class WitControllerProofModule : WitPluginBase, IWitControllerNode, IWitControllerHost
{
    #region WitPluginBase

    /// <summary>Registers the Proof variables, collections and activity adapters.</summary>
    /// <param name="services">The service collection of the engine host or node.</param>
    public override void Initialize(IServiceCollection services)
    {
        services.AddVariable<WitVariableProofCheckOptions>();
        services.AddVariable<WitVariableProofCheckPreflight>();
        services.AddVariable<WitVariableProofBatch>();
        services.AddVariable<WitVariableProofResultBatch>();
        services.AddVariable<WitVariableProofPreparation>();
        services.AddVariable<WitVariableProofRuntimeDiagnostics>();
        services.AddVariable<WitVariableProofVerificationPackage>();
        services.AddVariable<WitVariableProofVerificationResult>();
        services.AddVariable<WitVariableProofProfileRequest>();
        services.AddVariable<WitVariableProofProfileMade>();
        services.AddVariable<WitVariableProofProfileRef>();
        services.AddVariable<WitVariableProofCompiledPackage>();
        services.AddVariable<WitVariableProofCompiledExport>();
        services.AddVariable<WitVariableProofReplayModules>();
        services.AddVariable<WitVariableProofReplayOptions>();
        services.AddVariable<WitVariableProofReplayPreflight>();
        services.AddVariable<WitVariableProofChallengePackage>();
        services.AddVariable<WitVariableProofChallengeExport>();

        services.AddCollection<WitVariableProofBatchCollection>();
        services.AddCollection<WitVariableProofResultBatchCollection>();
        services.AddCollection<WitVariableProofPreparationCollection>();
        services.AddCollection<WitVariableProofVerificationPackageCollection>();
        services.AddCollection<WitVariableProofVerificationResultCollection>();
        services.AddCollection<WitVariableProofProfileRequestCollection>();
        services.AddCollection<WitVariableProofProfileMadeCollection>();
        services.AddCollection<WitVariableProofChallengePackageCollection>();
        services.AddCollection<WitVariableProofChallengeExportCollection>();
        services.AddCollection<WitVariableProofCompiledPackageCollection>();
        services.AddCollection<WitVariableProofCompiledExportCollection>();
        services.AddCollection<WitVariableProofReplayModulesCollection>();

        services.AddActivityAdapter<WitActivityProofPreflight, WitActivityAdapterProofPreflight>();
        services.AddActivityAdapter<WitActivityProofSplit, WitActivityAdapterProofSplit>();
        services.AddActivityAdapter<WitActivityProofBegin, WitActivityAdapterProofBegin>();
        services.AddActivityAdapter<WitActivityProofTake, WitActivityAdapterProofTake>();
        services.AddActivityAdapter<WitActivityProofPlan, WitActivityAdapterProofPlan>();
        services.AddActivityAdapter<WitActivityProofSettle, WitActivityAdapterProofSettle>();
        services.AddActivityAdapter<WitActivityProofCollect, WitActivityAdapterProofCollect>();
        services.AddActivityAdapter<WitActivityProofForget, WitActivityAdapterProofForget>();
        services.AddActivityAdapter<WitActivityProofPlanPreparations, WitActivityAdapterProofPlanPreparations>();
        services.AddActivityAdapter<WitActivityProofCapabilities, WitActivityAdapterProofCapabilities>();

        services.AddActivityAdapter<WitActivityProofCheckBatch, WitActivityAdapterProofCheckBatch>();
        services.AddActivityAdapter<WitActivityProofChallengeExport, WitActivityAdapterProofChallengeExport>();
        services.AddActivityAdapter<WitActivityProofConfirmBatch, WitActivityAdapterProofConfirmBatch>();
        services.AddActivityAdapter<WitActivityProofPrepareProfile, WitActivityAdapterProofPrepareProfile>();
        services.AddActivityAdapter<WitActivityProofRuntimeDiagnostics, WitActivityAdapterProofRuntimeDiagnostics>();
        services.AddActivityAdapter<WitActivityProofCompare, WitActivityAdapterProofCompare>();
        services.AddActivityAdapter<WitActivityProofKernel, WitActivityAdapterProofKernel>();
        services.AddActivityAdapter<WitActivityProofMakeProfile, WitActivityAdapterProofMakeProfile>();
        services.AddActivityAdapter<WitActivityProofExportCompiled, WitActivityAdapterProofExportCompiled>();
        services.AddActivityAdapter<WitActivityProofReplayModules, WitActivityAdapterProofReplayModules>();
    }

    #endregion
}
