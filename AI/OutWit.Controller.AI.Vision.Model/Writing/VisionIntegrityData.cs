using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Vision.Model.Ledger;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// The integrity document of a run (<c>vision-integrity/1</c>): Smt's <c>smt-integrity/1</c> with
/// packages as chunks. The copies made and how they compared (by digest, or within the tolerance), the
/// disputes and how they ended, the answers a lie was found in, the structural failures, the repairs
/// and why, the chunks left without a result, the results refused and the nodes' faults, the sampling,
/// the binding, every fan-out in numbers and every dispute by chunk. No machine is named. A host-side
/// value: it never travels.
/// </summary>
public sealed class VisionIntegrityData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionIntegrityData other)
            return false;

        return Chunks.Is(other.Chunks)
               && CopiesMade.Is(other.CopiesMade)
               && Compared.Is(other.Compared)
               && Agreements.Is(other.Agreements)
               && AgreementsWithinTolerance.Is(other.AgreementsWithinTolerance)
               && Disagreements.Is(other.Disagreements)
               && OneCopy.Is(other.OneCopy)
               && DisputeCauses.Is(other.DisputeCauses)
               && DisputeOutcomes.Is(other.DisputeOutcomes)
               && Lies.Is(other.Lies)
               && ChunksWithLies.Is(other.ChunksWithLies)
               && StructuralByWord.Is(other.StructuralByWord)
               && RepairsByReason.Is(other.RepairsByReason)
               && NoResult.Is(other.NoResult)
               && Rejected.Is(other.Rejected)
               && NodeFaults.Is(other.NodeFaults)
               && SamplingRate.Is(other.SamplingRate, tolerance)
               && Sampling.Is(other.Sampling)
               && Binding.Is(other.Binding)
               && ResultsBound.Is(other.ResultsBound)
               && ResultsUnbound.Is(other.ResultsUnbound)
               && FanOuts.Is(other.FanOuts)
               && Disputes.Is(other.Disputes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionIntegrityData Clone()
    {
        return new VisionIntegrityData
        {
            Chunks = Chunks,
            CopiesMade = CopiesMade,
            Compared = Compared,
            Agreements = Agreements,
            AgreementsWithinTolerance = AgreementsWithinTolerance,
            Disagreements = Disagreements,
            OneCopy = OneCopy,
            DisputeCauses = [.. DisputeCauses.Select(item => item.Clone())],
            DisputeOutcomes = [.. DisputeOutcomes.Select(item => item.Clone())],
            Lies = Lies,
            ChunksWithLies = ChunksWithLies,
            StructuralByWord = [.. StructuralByWord.Select(item => item.Clone())],
            RepairsByReason = [.. RepairsByReason.Select(item => item.Clone())],
            NoResult = NoResult,
            Rejected = [.. Rejected.Select(item => item.Clone())],
            NodeFaults = [.. NodeFaults.Select(item => item.Clone())],
            SamplingRate = SamplingRate,
            Sampling = Sampling,
            Binding = Binding,
            ResultsBound = ResultsBound,
            ResultsUnbound = ResultsUnbound,
            FanOuts = [.. FanOuts.Select(item => item.Clone())],
            Disputes = [.. Disputes.Select(item => item.Clone())]
        };
    }

    #endregion

    #region Properties

    /// <summary><c>chunks</c>: the chunks of the plan.</summary>
    [ToString]
    public int Chunks { get; init; }

    /// <summary><c>copies_made</c>: the answers taken, every round together.</summary>
    [ToString]
    public int CopiesMade { get; init; }

    /// <summary><c>compared</c>: the chunks first ruled on two taken answers or more (the render's, with the repair round's).</summary>
    [ToString]
    public int Compared { get; init; }

    /// <summary><c>agreements</c>: of those, the chunks whose answers agreed.</summary>
    [ToString]
    public int Agreements { get; init; }

    /// <summary><c>agreements_within_tolerance</c>: of those, the chunks whose answers agreed within the tolerance and not bit for bit.</summary>
    public int AgreementsWithinTolerance { get; init; }

    /// <summary><c>disagreements</c>: of the compared chunks, those whose answers disagreed.</summary>
    [ToString]
    public int Disagreements { get; init; }

    /// <summary><c>one_copy</c>: the chunks whose labels rest on one machine.</summary>
    [ToString]
    public int OneCopy { get; init; }

    /// <summary><c>dispute_causes</c>: by every word of <see cref="VisionRunWords.DISPUTE_CAUSES"/>; <c>disputes</c> is their sum.</summary>
    public List<VisionCountData> DisputeCauses { get; init; } = [];

    /// <summary><c>dispute_outcomes</c>: by every word of <see cref="VisionRunWords.DISPUTE_OUTCOMES"/>.</summary>
    public List<VisionCountData> DisputeOutcomes { get; init; } = [];

    /// <summary><c>lies</c>: taken answers whose labels are not the settled ones.</summary>
    [ToString]
    public int Lies { get; init; }

    /// <summary><c>chunks_with_lies</c>: the chunks a lie was found in.</summary>
    public int ChunksWithLies { get; init; }

    /// <summary><c>structural_by_word</c>: the frames that failed a structural check, by every word of <see cref="VisionRunWords.STRUCTURAL_WORDS"/>.</summary>
    public List<VisionCountData> StructuralByWord { get; init; } = [];

    /// <summary><c>repairs_by_reason</c>: the chunks the repair round sent out again, by every word of <see cref="VisionRunWords.REPAIR_REASONS"/>; <c>repairs</c> is their sum.</summary>
    public List<VisionCountData> RepairsByReason { get; init; } = [];

    /// <summary><c>no_result</c>: the chunks left without a taken answer.</summary>
    [ToString]
    public int NoResult { get; init; }

    /// <summary><c>rejected</c>: the results refused, by every word of <see cref="VisionRunWords.REJECTED"/>; <c>rejected_results</c> is their sum.</summary>
    public List<VisionCountData> Rejected { get; init; } = [];

    /// <summary><c>node_faults_by_code</c>: by every word of Render's <c>RenderAnnotatedFault.All</c>; <c>node_faults</c> is their sum.</summary>
    public List<VisionCountData> NodeFaults { get; init; } = [];

    /// <summary><c>sampling_rate</c>: the share of chunks the run asked to render twice.</summary>
    public double SamplingRate { get; init; }

    /// <summary><c>sampling</c>: one of <see cref="VisionRunWords.SAMPLINGS"/>.</summary>
    [ToString]
    public string Sampling { get; init; } = "";

    /// <summary><c>binding</c>: one of <see cref="VisionRunWords.BINDINGS"/>.</summary>
    [ToString]
    public string Binding { get; init; } = "";

    /// <summary><c>results_bound</c>.</summary>
    public int ResultsBound { get; init; }

    /// <summary><c>results_unbound</c>.</summary>
    public int ResultsUnbound { get; init; }

    /// <summary><c>fan_outs</c>: every fan-out, in the order they ran.</summary>
    public List<VisionLedgerFanOutData> FanOuts { get; init; } = [];

    /// <summary><c>disputes</c>: every dispute, by chunk.</summary>
    public List<VisionDisputeData> Disputes { get; init; } = [];

    #endregion
}
