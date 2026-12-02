using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Manifest;

/// <summary>
/// One module of the compiled form: its name and the SHA-256 of each of its files, null where the
/// module has no such file.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofReplayManifestModuleData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayManifestModuleData other)
            return false;

        return Module.Is(other.Module)
               && Olean.Is(other.Olean)
               && OleanServer.Is(other.OleanServer)
               && OleanPrivate.Is(other.OleanPrivate)
               && Ir.Is(other.Ir);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayManifestModuleData Clone()
    {
        return new ProofReplayManifestModuleData
        {
            Module = Module,
            Olean = Olean,
            OleanServer = OleanServer,
            OleanPrivate = OleanPrivate,
            Ir = Ir
        };
    }

    #endregion

    #region Properties

    /// <summary><c>module</c>: the module's name.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Module { get; set; } = "";

    /// <summary><c>olean</c>.</summary>
    [MemoryPackOrder(1)]
    public string? Olean { get; set; }

    /// <summary><c>olean_server</c>.</summary>
    [MemoryPackOrder(2)]
    public string? OleanServer { get; set; }

    /// <summary><c>olean_private</c>.</summary>
    [MemoryPackOrder(3)]
    public string? OleanPrivate { get; set; }

    /// <summary><c>ir</c>.</summary>
    [MemoryPackOrder(4)]
    public string? Ir { get; set; }

    #endregion
}
