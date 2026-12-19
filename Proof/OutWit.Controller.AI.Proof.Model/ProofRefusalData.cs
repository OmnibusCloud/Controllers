using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// Why a Lean text was not taken (<c>proof.refusal@1</c>, a part of the preflights): the item it
/// belongs to, the first rule it broke, where, and a sentence a person can act on. Two machines that read the same text under the same limits give the same refusal,
/// member for member.
/// <para>
/// Of the text a refusal shows one token at most (<see cref="Construct"/>), cut to 64 characters
/// and with a blank for whatever would break the line or hide text; the sentence holds no more
/// of the text than that token.
/// </para>
/// <para>
/// Published into the platform's job document vocabulary as <c>proof.refusal@1</c>, as a part of the
/// preflights' documents.
/// </para>
/// </summary>
[JobDocumentContract("proof.refusal@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence: MemoryPack throws on a payload of more members than its
// reader knows, so appending a member is no compatible change on its own.
public sealed partial class ProofRefusalData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members.</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members (the type has none).</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofRefusalData other)
            return false;

        return Row.Is(other.Row)
               && Id.Is(other.Id)
               && Field.Is(other.Field)
               && Line.Is(other.Line)
               && Construct.Is(other.Construct)
               && Code.Is(other.Code)
               && Reason.Is(other.Reason);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofRefusalData Clone()
    {
        return new ProofRefusalData
        {
            Row = Row,
            Id = Id,
            Field = Field,
            Line = Line,
            Construct = Construct,
            Code = Code,
            Reason = Reason
        };
    }

    #endregion

    #region Properties

    /// <summary>
    /// <c>Row</c>: the line of the set the item stands on, from 1, blank lines counted; 0 for a
    /// text that is no item of a set (a module of a challenge). The check of a text does not know
    /// it: whoever holds the set sets it (0 until then).
    /// </summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Row { get; set; }

    /// <summary>
    /// <c>Id</c>: the item's id, as the set gave it; empty for a text that is no item of a set,
    /// and for a row whose id could not be read. Set by whoever holds the set (empty until then).
    /// </summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Id { get; set; } = "";

    /// <summary>
    /// Which text of the item it is (<c>challenge</c>, <c>solution</c>), or the module's name.
    /// Set by whoever holds the item or the challenge (empty until then).
    /// </summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Field { get; set; } = "";

    /// <summary>
    /// The line of the text the refusal is about (the first line is 1); 0 when the refusal is
    /// about the text as a whole and not about a place in it.
    /// </summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int Line { get; set; }

    /// <summary>
    /// The one token the refusal is about, as it may be shown: at most 64 characters, on one
    /// plain line. Empty when the refusal is about no token.
    /// </summary>
    [MemoryPackOrder(4)]
    public string Construct { get; set; } = "";

    /// <summary>The code of the rule (one of <see cref="ProofRunRefusals.SANITIZER_CODES"/>). Empty on an object nothing has filled.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Code { get; set; } = "";

    /// <summary>What is wrong, in a sentence a person can act on. Of the text it holds no more than <see cref="Construct"/>.</summary>
    [MemoryPackOrder(6)]
    public string Reason { get; set; } = "";

    #endregion
}
