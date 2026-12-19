using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Challenge;

/// <summary>
/// One Lean option a challenge is elaborated with: its name, from the allow-list, and its value as Lean
/// reads it (<c>true</c>, <c>false</c> or a number).
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofChallengeOptionData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofChallengeOptionData other)
            return false;

        return Name.Is(other.Name)
               && Value.Is(other.Value);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofChallengeOptionData Clone()
    {
        return new ProofChallengeOptionData
        {
            Name = Name,
            Value = Value
        };
    }

    #endregion

    #region Properties

    /// <summary>The option's name.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Name { get; set; } = "";

    /// <summary>The option's value as Lean reads it.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Value { get; set; } = "";

    #endregion
}
