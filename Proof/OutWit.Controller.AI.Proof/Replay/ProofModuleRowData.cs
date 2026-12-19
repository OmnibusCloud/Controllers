using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// One module's replay, a row of the blob <c>Proof.ReplayModules</c> returns: how its <c>leanchecker</c> process
/// ended and what that means, and what it cost.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
public sealed partial class ProofModuleRowData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofModuleRowData other)
            return false;

        return Index.Is(other.Index)
               && Module.Is(other.Module)
               && Execution.Is(other.Execution)
               && Outcome.Is(other.Outcome)
               && Refusal.Is(other.Refusal)
               && Message.Is(other.Message)
               && ExitCode.Is(other.ExitCode)
               && Signal.Is(other.Signal)
               && Seconds.Is(other.Seconds, tolerance)
               && PeakBytes.Is(other.PeakBytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofModuleRowData Clone()
    {
        return new ProofModuleRowData
        {
            Index = Index,
            Module = Module,
            Execution = Execution,
            Outcome = Outcome,
            Refusal = Refusal,
            Message = Message,
            ExitCode = ExitCode,
            Signal = Signal,
            Seconds = Seconds,
            PeakBytes = PeakBytes
        };
    }

    #endregion

    #region Properties

    /// <summary>The module's place in the manifest's list.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Index { get; set; }

    /// <summary>The module, as Lean names it.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Module { get; set; } = "";

    /// <summary>How its process ended, classified.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Execution { get; set; } = "";

    /// <summary><c>accepted</c>, <c>kernel_rejected</c>, or <c>undetermined</c>.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Outcome { get; set; } = "";

    /// <summary><c>load_error</c>, or empty.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Refusal { get; set; } = "";

    /// <summary>The program's message of a rejection, a refusal or a crash, normalised and cut; empty when it accepted.</summary>
    [MemoryPackOrder(5)]
    public string Message { get; set; } = "";

    /// <summary>The exit code; null when it did not exit by itself.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public int? ExitCode { get; set; }

    /// <summary>The signal it died by; null when none.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public int? Signal { get; set; }

    /// <summary>Its wall-clock seconds; null when it never ran.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public double? Seconds { get; set; }

    /// <summary>The peak of its process tree; null when it never ran.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public long? PeakBytes { get; set; }

    #endregion
}
