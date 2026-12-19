using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The first error Lean reported about a <c>check</c> item's solution: where it is in the solution's
/// text, and Lean's message, normalised and cut to 1,024 characters.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofErrorData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofErrorData other)
            return false;

        return Line.Is(other.Line)
               && Column.Is(other.Column)
               && Message.Is(other.Message);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofErrorData Clone()
    {
        return new ProofErrorData
        {
            Line = Line,
            Column = Column,
            Message = Message
        };
    }

    #endregion

    #region Properties

    /// <summary>The line in the solution's text (the first line is 1).</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Line { get; set; }

    /// <summary>The column in that line (the first column is 0).</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public int Column { get; set; }

    /// <summary>Lean's message, normalised, at most 1,024 characters.</summary>
    [MemoryPackOrder(2)]
    public string Message { get; set; } = "";

    #endregion
}
