using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What one copy of <c>Proof.ExportCompiled</c> returns: the export it made from the files (as a blob) and its
/// identity, the pre-check's verdict and counts, the statement check's outcome, message and axioms, how the copy ended,
/// and what each step cost. Nothing names the machine or its platform.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
public sealed partial class ProofCompiledExportData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCompiledExportData other)
            return false;

        return Ticket.Is(other.Ticket)
               && FaultCode.Is(other.FaultCode)
               && FaultMessage.Is(other.FaultMessage)
               && Execution.Is(other.Execution)
               && Refusal.Is(other.Refusal)
               && Message.Is(other.Message)
               && Export.Check(other.Export)
               && Precheck.Check(other.Precheck)
               && ChallengeSha256.Is(other.ChallengeSha256)
               && CheckOutcome.Is(other.CheckOutcome)
               && CheckExecution.Is(other.CheckExecution)
               && CheckMessage.Is(other.CheckMessage)
               && AxiomsUsed.Is(other.AxiomsUsed)
               && Steps.Is(other.Steps)
               && Seconds.Is(other.Seconds, tolerance)
               && PeakBytes.Is(other.PeakBytes)
               && Caps.Check(other.Caps)
               && Sandbox.Is(other.Sandbox);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCompiledExportData Clone()
    {
        return new ProofCompiledExportData
        {
            Ticket = Ticket,
            FaultCode = FaultCode,
            FaultMessage = FaultMessage,
            Execution = Execution,
            Refusal = Refusal,
            Message = Message,
            Export = Export?.Clone(),
            Precheck = Precheck?.Clone(),
            ChallengeSha256 = ChallengeSha256,
            CheckOutcome = CheckOutcome,
            CheckExecution = CheckExecution,
            CheckMessage = CheckMessage,
            AxiomsUsed = AxiomsUsed is null ? null : [.. AxiomsUsed],
            Steps = [.. Steps.Select(item => item.Clone())],
            Seconds = Seconds,
            PeakBytes = PeakBytes,
            Caps = Caps?.Clone(),
            Sandbox = Sandbox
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

    /// <summary>How the copy ended, classified.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Execution { get; set; } = "";

    /// <summary><c>load_error</c>, a code of the pre-check, an archive's refusal, or empty.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Refusal { get; set; } = "";

    /// <summary>Why it ended as it did, normalised; empty when it completed without a refusal.</summary>
    [MemoryPackOrder(5)]
    public string Message { get; set; } = "";

    /// <summary>The export, packed as a blob, with its identity after decompression; null when none was made whole.</summary>
    [MemoryPackOrder(6)]
    public ProofExportBlobData? Export { get; set; }

    /// <summary>The pre-check's verdict and counts; null when it did not run.</summary>
    [MemoryPackOrder(7)]
    public ProofExportCheckData? Precheck { get; set; }

    /// <summary>The SHA-256 of the challenge's export the copy read; null when it read none.</summary>
    [MemoryPackOrder(8)]
    public string? ChallengeSha256 { get; set; }

    /// <summary>The statement check: <c>passed</c>, <c>statement_mismatch</c>, <c>axioms_refused</c>, or <c>undetermined</c>; null when it did not run.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public string? CheckOutcome { get; set; }

    /// <summary>How the statement check's program ended; null when it did not run.</summary>
    [ToString]
    [MemoryPackOrder(10)]
    public string? CheckExecution { get; set; }

    /// <summary>The comparator's message of a refusal, normalised; null when there is none.</summary>
    [MemoryPackOrder(11)]
    public string? CheckMessage { get; set; }

    /// <summary>The axioms the export refers to, sorted, when the check passed; null otherwise.</summary>
    [MemoryPackOrder(12)]
    public List<string>? AxiomsUsed { get; set; }

    /// <summary>What each step cost, in order.</summary>
    [MemoryPackOrder(13)]
    public List<ProofCompiledStepData> Steps { get; set; } = [];

    /// <summary>The copy's wall-clock seconds; null when nothing ran.</summary>
    [ToString]
    [MemoryPackOrder(14)]
    public double? Seconds { get; set; }

    /// <summary>The largest peak of any of its process trees; null when none was measured.</summary>
    [ToString]
    [MemoryPackOrder(15)]
    public long? PeakBytes { get; set; }

    /// <summary>The caps the copy ran under.</summary>
    [MemoryPackOrder(16)]
    public ProofCapsData? Caps { get; set; }

    /// <summary>The sandbox the copy's programs ran in: <c>bwrap</c> or <c>none</c>; empty when none started.</summary>
    [ToString]
    [MemoryPackOrder(17)]
    public string Sandbox { get; set; } = "";

    #endregion
}
