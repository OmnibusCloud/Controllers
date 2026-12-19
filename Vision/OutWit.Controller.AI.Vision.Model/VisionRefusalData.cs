using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// One reason a preflight refuses a run, or warns about it: a word and a fixed sentence that says
/// what, by numbers and the option's name, never by an object's name, a path or a machine.
/// <para>
/// Published into the platform's job document vocabulary as <c>vision.refusal@1</c>, as a part of the
/// preflight's document.
/// </para>
/// </summary>
[JobDocumentContract("vision.refusal@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionRefusalData : ModelBase
{
    #region Functions

    /// <summary>Makes a refusal.</summary>
    /// <param name="code">Its word.</param>
    /// <param name="detail">Its sentence.</param>
    /// <returns>The refusal.</returns>
    public static VisionRefusalData Of(string code, string detail)
    {
        return new VisionRefusalData { Code = code, Detail = detail };
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionRefusalData other)
            return false;

        return Code.Is(other.Code)
               && Detail.Is(other.Detail);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionRefusalData Clone()
    {
        return new VisionRefusalData { Code = Code, Detail = Detail };
    }

    #endregion

    #region Properties

    /// <summary>The word: one of <see cref="VisionPreflightWords.REFUSALS"/> or <see cref="VisionPreflightWords.WARNINGS"/>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Code { get; set; } = "";

    /// <summary>What, in a fixed sentence.</summary>
    [MemoryPackOrder(1)]
    public string Detail { get; set; } = "";

    #endregion
}
