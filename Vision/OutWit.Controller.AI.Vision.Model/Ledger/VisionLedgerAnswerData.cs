using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Ledger;

/// <summary>
/// One result that came back for a chunk, in one fan-out: taken, refused (by a word of
/// <see cref="VisionRunWords.REJECTED"/>) or a node's fault (a word of Render's
/// <c>RenderAnnotatedFault</c>), whether the platform bound it to the chunk, its digests, and whether
/// the settlement found a lie in it. It names no machine.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionLedgerAnswerData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionLedgerAnswerData other)
            return false;

        return Round.Is(other.Round)
               && Bound.Is(other.Bound)
               && Refusal.Is(other.Refusal)
               && Fault.Is(other.Fault)
               && LabelDigest.Is(other.LabelDigest)
               && ImagesSha256.Is(other.ImagesSha256)
               && BlenderVersion.Is(other.BlenderVersion)
               && ReaderVersion.Is(other.ReaderVersion)
               && Lie.Is(other.Lie);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionLedgerAnswerData Clone()
    {
        return new VisionLedgerAnswerData
        {
            Round = Round,
            Bound = Bound,
            Refusal = Refusal,
            Fault = Fault,
            LabelDigest = LabelDigest,
            ImagesSha256 = ImagesSha256,
            BlenderVersion = BlenderVersion,
            ReaderVersion = ReaderVersion,
            Lie = Lie
        };
    }

    #endregion

    #region Properties

    /// <summary>The fan-out it came back from: one of <see cref="VisionRunWords.ROUNDS"/>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Round { get; set; } = "";

    /// <summary>Whether the platform told the host which chunk it answers (Grid 1.4.0 and later).</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public bool Bound { get; set; }

    /// <summary>Why the host refused it (<see cref="VisionRunWords.REJECTED"/>); empty when it was taken or is a fault.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Refusal { get; set; } = "";

    /// <summary>The node's fault (Render's <c>RenderAnnotatedFault</c>); empty when there is none.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Fault { get; set; } = "";

    /// <summary>The package label digest of a taken answer; empty otherwise.</summary>
    [MemoryPackOrder(4)]
    public string LabelDigest { get; set; } = "";

    /// <summary>The SHA-256 of a taken answer's images archive; empty otherwise.</summary>
    [MemoryPackOrder(5)]
    public string ImagesSha256 { get; set; } = "";

    /// <summary>The Blender version the result names; empty when it names none.</summary>
    [MemoryPackOrder(6)]
    public string BlenderVersion { get; set; } = "";

    /// <summary>The EXR reader the result names; empty when it names none.</summary>
    [MemoryPackOrder(7)]
    public string ReaderVersion { get; set; } = "";

    /// <summary>Whether it is a lie: a taken answer whose labels are not the settled ones, by digest or within the tolerance.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public bool Lie { get; set; }

    #endregion

    #region Calculated

    /// <summary>Whether the host took it: neither refused nor a fault.</summary>
    [MemoryPackIgnore]
    public bool Taken => Refusal.Length == 0 && Fault.Length == 0;

    #endregion
}
