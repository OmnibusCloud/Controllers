using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Manifest;

/// <summary>
/// The compiled form's archive and its modules: one entry a module of the project's own packages,
/// module names unique, with the SHA-256 of each of its files; and the module whose environment holds
/// the main theorems, which the export is made from.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofReplayManifestCompiledData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayManifestCompiledData other)
            return false;

        return BlobSha256.Is(other.BlobSha256)
               && BlobBytes.Is(other.BlobBytes)
               && Archive.Is(other.Archive)
               && Modules.Is(other.Modules)
               && SolutionModule.Is(other.SolutionModule);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayManifestCompiledData Clone()
    {
        return new ProofReplayManifestCompiledData
        {
            BlobSha256 = BlobSha256,
            BlobBytes = BlobBytes,
            Archive = Archive,
            Modules = [.. Modules.Select(item => item.Clone())],
            SolutionModule = SolutionModule
        };
    }

    #endregion

    #region Properties

    /// <summary><c>blob_sha256</c>: the archive as uploaded.</summary>
    [MemoryPackOrder(0)]
    public string BlobSha256 { get; set; } = "";

    /// <summary><c>blob_bytes</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public long BlobBytes { get; set; }

    /// <summary><c>archive</c>: <c>zip</c>.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Archive { get; set; } = "";

    /// <summary><c>modules</c>.</summary>
    [MemoryPackOrder(3)]
    public List<ProofReplayManifestModuleData> Modules { get; set; } = [];

    /// <summary>
    /// <c>solution_module</c>: one of <see cref="Modules"/>, the module whose environment holds the main
    /// theorems; the export is made from it. Null when a sender of the first layout wrote none.
    /// </summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string? SolutionModule { get; set; }

    #endregion
}
