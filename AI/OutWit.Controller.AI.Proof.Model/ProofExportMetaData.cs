using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// What the first line of an export says, and whether it is the meta line the pre-check asks
/// for: the bounded look a server takes at an export before any machine reads the whole of it.
/// The values are the line's own, each at most 64 printable ASCII characters; they are empty
/// when the line is not a meta object, and there with the refusal when it is one that names
/// another exporter, format or Lean build than expected.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence: MemoryPack throws on a payload of more members than its
// reader knows, so appending a member is no compatible change on its own.
public sealed partial class ProofExportMetaData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members.</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members (the type has none).</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofExportMetaData other)
            return false;

        return Verdict.Is(other.Verdict)
               && Reason.Is(other.Reason)
               && Exporter.Is(other.Exporter)
               && ExporterVersion.Is(other.ExporterVersion)
               && Format.Is(other.Format)
               && Lean.Is(other.Lean)
               && LeanGithash.Is(other.LeanGithash);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofExportMetaData Clone()
    {
        return new ProofExportMetaData
        {
            Verdict = Verdict,
            Reason = Reason,
            Exporter = Exporter,
            ExporterVersion = ExporterVersion,
            Format = Format,
            Lean = Lean,
            LeanGithash = LeanGithash
        };
    }

    #endregion

    #region Properties

    /// <summary>
    /// <see cref="ProofExportCodes.ACCEPTED"/> when the first line is the meta line asked for, or
    /// the code of the refusal. Empty on an object nothing has filled: never a verdict.
    /// </summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Verdict { get; set; } = "";

    /// <summary>What is wrong, in a sentence; empty when the line was accepted.</summary>
    [MemoryPackOrder(1)]
    public string Reason { get; set; } = "";

    /// <summary>The exporter's name, as the line gives it.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Exporter { get; set; } = "";

    /// <summary>The exporter's version.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string ExporterVersion { get; set; } = "";

    /// <summary>The version of the export's format.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Format { get; set; } = "";

    /// <summary>The version of the Lean build that wrote the export.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Lean { get; set; } = "";

    /// <summary>The git hash of that Lean build.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public string LeanGithash { get; set; } = "";

    /// <summary>Whether the first line is the meta line asked for.</summary>
    [MemoryPackIgnore]
    public bool IsAccepted => Verdict == ProofExportCodes.ACCEPTED;

    #endregion
}
