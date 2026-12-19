using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What <c>Proof.MakeProfile</c> returns: the profile's document the node made (as a blob), what it holds, and what
/// it took. Two machines' documents are equal when they received the same bytes from Mathlib's cache. Numbers,
/// versions and digests: nothing names the machine.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
public sealed partial class ProofProfileMadeData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofProfileMadeData other)
            return false;

        return Ticket.Is(other.Ticket)
               && FaultCode.Is(other.FaultCode)
               && FaultMessage.Is(other.FaultMessage)
               && Profile.Check(other.Profile)
               && LtarFiles.Is(other.LtarFiles)
               && LtarBytes.Is(other.LtarBytes)
               && EnvironmentFiles.Is(other.EnvironmentFiles)
               && EnvironmentBytes.Is(other.EnvironmentBytes)
               && Seconds.Is(other.Seconds, tolerance)
               && FetchedBytes.Is(other.FetchedBytes)
               && Steps.Is(other.Steps);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofProfileMadeData Clone()
    {
        return new ProofProfileMadeData
        {
            Ticket = Ticket,
            FaultCode = FaultCode,
            FaultMessage = FaultMessage,
            Profile = Profile?.Clone(),
            LtarFiles = LtarFiles,
            LtarBytes = LtarBytes,
            EnvironmentFiles = EnvironmentFiles,
            EnvironmentBytes = EnvironmentBytes,
            Seconds = Seconds,
            FetchedBytes = FetchedBytes,
            Steps = [.. Steps.Select(item => item.Clone())]
        };
    }

    #endregion

    #region Properties

    /// <summary>The ticket of the package the result answers. Never written to a document.</summary>
    [MemoryPackOrder(0)]
    public string Ticket { get; set; } = "";

    /// <summary>Empty when the node worked on the package; else why it could not, one of the node faults.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string FaultCode { get; set; } = "";

    /// <summary>The sentence that goes with the fault, in fixed words.</summary>
    [MemoryPackOrder(2)]
    public string FaultMessage { get; set; } = "";

    /// <summary>The document made; null when none was.</summary>
    [MemoryPackOrder(3)]
    public ProofProfileRefData? Profile { get; set; }

    /// <summary>How many packed files Mathlib's cache gave.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int LtarFiles { get; set; }

    /// <summary>Their bytes.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public long LtarBytes { get; set; }

    /// <summary>The files Lean reads once they are unpacked.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public int EnvironmentFiles { get; set; }

    /// <summary>Their bytes.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public long EnvironmentBytes { get; set; }

    /// <summary>The seconds the making took, the toolchain's preparation among them.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public double Seconds { get; set; }

    /// <summary>The bytes taken from the network.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public long FetchedBytes { get; set; }

    /// <summary>What each step took.</summary>
    [MemoryPackOrder(10)]
    public List<ProofPreparationStepData> Steps { get; set; } = [];

    #endregion
}
