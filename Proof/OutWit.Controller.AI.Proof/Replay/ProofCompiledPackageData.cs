using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What one activity of the compiled form on a node is given (<c>Proof.ExportCompiled</c>, <c>Proof.ReplayModules</c>):
/// the revision's profile, the manifest's Lean, the project's archive and its modules (as blobs), the solution module,
/// the theorems and the axiom policy, the challenge's export (for the export), the modules of the batch (for the
/// replay), and the caps the copy runs under. Two copies of one package run on two different machines.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
public sealed partial class ProofCompiledPackageData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCompiledPackageData other)
            return false;

        return Verification.Is(other.Verification)
               && Ticket.Is(other.Ticket)
               && RequiredControllerVersion.Is(other.RequiredControllerVersion)
               && Profile.Check(other.Profile)
               && Lean.Is(other.Lean)
               && LeanGithash.Is(other.LeanGithash)
               && Mathlib.Is(other.Mathlib)
               && ArchiveBlobId.Is(other.ArchiveBlobId)
               && ArchiveSha256.Is(other.ArchiveSha256)
               && ArchiveBytes.Is(other.ArchiveBytes)
               && ModulesBlobId.Is(other.ModulesBlobId)
               && ModulesSha256.Is(other.ModulesSha256)
               && ModulesBytes.Is(other.ModulesBytes)
               && ModuleCount.Is(other.ModuleCount)
               && SolutionModule.Is(other.SolutionModule)
               && Theorems.Is(other.Theorems)
               && PermittedAxioms.Is(other.PermittedAxioms)
               && AllowNative.Is(other.AllowNative)
               && Challenge.Check(other.Challenge)
               && Batch.Is(other.Batch)
               && Caps.Check(other.Caps);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCompiledPackageData Clone()
    {
        return new ProofCompiledPackageData
        {
            Verification = Verification,
            Ticket = Ticket,
            RequiredControllerVersion = RequiredControllerVersion,
            Profile = Profile?.Clone(),
            Lean = Lean,
            LeanGithash = LeanGithash,
            Mathlib = Mathlib,
            ArchiveBlobId = ArchiveBlobId,
            ArchiveSha256 = ArchiveSha256,
            ArchiveBytes = ArchiveBytes,
            ModulesBlobId = ModulesBlobId,
            ModulesSha256 = ModulesSha256,
            ModulesBytes = ModulesBytes,
            ModuleCount = ModuleCount,
            SolutionModule = SolutionModule,
            Theorems = [.. Theorems],
            PermittedAxioms = [.. PermittedAxioms],
            AllowNative = AllowNative,
            Challenge = Challenge?.Clone(),
            Batch = [.. Batch],
            Caps = Caps?.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary><c>export_compiled</c> or <c>fast</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Verification { get; set; } = "";

    /// <summary>The package's ticket. Never written to a document.</summary>
    [MemoryPackOrder(1)]
    public string Ticket { get; set; } = "";

    /// <summary>The version of the controller the job runs on.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string RequiredControllerVersion { get; set; } = "";

    /// <summary>The revision's replay profile; null when the revision is the <c>check</c> profile's.</summary>
    [MemoryPackOrder(3)]
    public ProofProfileRefData? Profile { get; set; }

    /// <summary>The manifest's Lean version: the export's first line must name it.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Lean { get; set; } = "";

    /// <summary>The manifest's Lean build: the export's first line must name it.</summary>
    [MemoryPackOrder(5)]
    public string LeanGithash { get; set; } = "";

    /// <summary>The manifest's Mathlib commit: the profile's revision.</summary>
    [MemoryPackOrder(6)]
    public string Mathlib { get; set; } = "";

    /// <summary>The blob with the project's compiled files (a zip).</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public Guid ArchiveBlobId { get; set; }

    /// <summary>The archive's SHA-256, as the manifest states it.</summary>
    [MemoryPackOrder(8)]
    public string ArchiveSha256 { get; set; } = "";

    /// <summary>The archive's size, as the manifest states it.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public long ArchiveBytes { get; set; }

    /// <summary>The blob with the manifest's modules, in its order (the controller's package form).</summary>
    [MemoryPackOrder(10)]
    public Guid ModulesBlobId { get; set; }

    /// <summary>SHA-256 of that blob's bytes.</summary>
    [MemoryPackOrder(11)]
    public string ModulesSha256 { get; set; } = "";

    /// <summary>Size of that blob in bytes.</summary>
    [MemoryPackOrder(12)]
    public long ModulesBytes { get; set; }

    /// <summary>The manifest's modules.</summary>
    [ToString]
    [MemoryPackOrder(13)]
    public int ModuleCount { get; set; }

    /// <summary>The module whose environment holds the main theorems: one of the modules.</summary>
    [ToString]
    [MemoryPackOrder(14)]
    public string SolutionModule { get; set; } = "";

    /// <summary>The main theorems, in the manifest's order.</summary>
    [MemoryPackOrder(15)]
    public List<string> Theorems { get; set; } = [];

    /// <summary>The axioms an accepted proof may use; empty: none at all.</summary>
    [MemoryPackOrder(16)]
    public List<string> PermittedAxioms { get; set; } = [];

    /// <summary>Whether native-evaluation axioms are permitted.</summary>
    [ToString]
    [MemoryPackOrder(17)]
    public bool AllowNative { get; set; }

    /// <summary>The challenge's export (<c>export_compiled</c>); null in a <c>fast</c> package.</summary>
    [MemoryPackOrder(18)]
    public ProofExportBlobData? Challenge { get; set; }

    /// <summary>The modules to replay, by their places in the manifest's list (<c>fast</c>); empty in an export's package.</summary>
    [MemoryPackOrder(19)]
    public List<int> Batch { get; set; } = [];

    /// <summary>The caps the copy runs under: each process's memory, and the wall-clock of the whole copy; null: the controller's own.</summary>
    [MemoryPackOrder(20)]
    public ProofCapsData? Caps { get; set; }

    #endregion
}
