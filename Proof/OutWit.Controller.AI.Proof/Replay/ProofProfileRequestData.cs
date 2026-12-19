using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What <c>Proof.MakeProfile</c> is given: the revision whose replay profile a node makes with Mathlib's own tool,
/// and the Lean release its manifest names.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
public sealed partial class ProofProfileRequestData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofProfileRequestData other)
            return false;

        return Ticket.Is(other.Ticket)
               && RequiredControllerVersion.Is(other.RequiredControllerVersion)
               && Lean.Is(other.Lean)
               && LeanGithash.Is(other.LeanGithash)
               && Mathlib.Is(other.Mathlib)
               && MathlibTag.Is(other.MathlibTag);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofProfileRequestData Clone()
    {
        return new ProofProfileRequestData
        {
            Ticket = Ticket,
            RequiredControllerVersion = RequiredControllerVersion,
            Lean = Lean,
            LeanGithash = LeanGithash,
            Mathlib = Mathlib,
            MathlibTag = MathlibTag
        };
    }

    #endregion

    #region Properties

    /// <summary>The package's ticket: 16 random bytes as 32 lower-case hex characters. Never written to a document.</summary>
    [MemoryPackOrder(0)]
    public string Ticket { get; set; } = "";

    /// <summary>The version of the controller the job runs on; a node on another version refuses the package.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string RequiredControllerVersion { get; set; } = "";

    /// <summary>The revision's Lean version, as its <c>lean-toolchain</c> names it.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Lean { get; set; } = "";

    /// <summary>The commit that Lean release was built from.</summary>
    [MemoryPackOrder(3)]
    public string LeanGithash { get; set; } = "";

    /// <summary>Mathlib's full commit.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Mathlib { get; set; } = "";

    /// <summary>Mathlib's tag of that commit, when the job names one; null otherwise.</summary>
    [MemoryPackOrder(5)]
    public string? MathlibTag { get; set; }

    #endregion
}
