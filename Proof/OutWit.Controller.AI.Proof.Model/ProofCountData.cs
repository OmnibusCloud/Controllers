using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// One count of a summary: a name (a refusal code, a sandbox) and how many times it was met. A list of
/// these is a summary's table, in the order the summary gives it. A part of the preflight's document
/// (<c>proof.count@1</c>) and of the certificate's copies by sandbox.
/// <para>
/// Published into the platform's job document vocabulary as <c>proof.count@1</c>, as a part of the
/// preflight's document.
/// </para>
/// </summary>
[JobDocumentContract("proof.count@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCountData : ModelBase
{
    #region Functions

    /// <summary>Makes a count.</summary>
    /// <param name="name">What is counted.</param>
    /// <param name="count">How many times.</param>
    /// <returns>The count.</returns>
    public static ProofCountData Of(string name, int count)
    {
        return new ProofCountData { Name = name, Count = count };
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCountData other)
            return false;

        return Name.Is(other.Name)
               && Count.Is(other.Count);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCountData Clone()
    {
        return new ProofCountData
        {
            Name = Name,
            Count = Count
        };
    }

    #endregion

    #region Properties

    /// <summary>What is counted.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Name { get; set; } = "";

    /// <summary>How many times it was met.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public int Count { get; set; }

    #endregion
}
