using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// What the integrity document says of a run that its settled rows and steps do not: the run's ledger
/// of copies, comparisons, lies, failures, repairs, refused results, node faults and bindings, the
/// pre-check's disagreements, the fan-outs and the disputes. Counted by the host as results come back;
/// never a machine. A host-side value: it never travels.
/// </summary>
public sealed class ProofIntegrityData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofIntegrityData other)
            return false;

        return CopiesMade.Is(other.CopiesMade)
               && Compared.Is(other.Compared)
               && Agreements.Is(other.Agreements)
               && Disagreements.Is(other.Disagreements)
               && DisputeCauses.Is(other.DisputeCauses)
               && Lies.Is(other.Lies)
               && WithLies.Is(other.WithLies)
               && ExecutionFailures.Is(other.ExecutionFailures)
               && RepairsByReason.Is(other.RepairsByReason)
               && Rejected.Is(other.Rejected)
               && NodeFaults.Is(other.NodeFaults)
               && ResultsBound.Is(other.ResultsBound)
               && ResultsUnbound.Is(other.ResultsUnbound)
               && PrecheckDisagreements.Is(other.PrecheckDisagreements)
               && ChallengeExportsDisagree.Is(other.ChallengeExportsDisagree)
               && FanOuts.Is(other.FanOuts)
               && Disputes.Is(other.Disputes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofIntegrityData Clone()
    {
        return new ProofIntegrityData
        {
            CopiesMade = CopiesMade,
            Compared = Compared,
            Agreements = Agreements,
            Disagreements = Disagreements,
            DisputeCauses = [.. DisputeCauses.Select(item => item.Clone())],
            Lies = Lies,
            WithLies = WithLies,
            ExecutionFailures = [.. ExecutionFailures.Select(item => item.Clone())],
            RepairsByReason = [.. RepairsByReason.Select(item => item.Clone())],
            Rejected = [.. Rejected.Select(item => item.Clone())],
            NodeFaults = [.. NodeFaults.Select(item => item.Clone())],
            ResultsBound = ResultsBound,
            ResultsUnbound = ResultsUnbound,
            PrecheckDisagreements = PrecheckDisagreements,
            ChallengeExportsDisagree = ChallengeExportsDisagree,
            FanOuts = [.. FanOuts.Select(item => item.Clone())],
            Disputes = [.. Disputes.Select(item => item.Clone())]
        };
    }

    #endregion

    #region Properties

    /// <summary><c>copies_made</c>: answers taken, every round together.</summary>
    [ToString]
    public int CopiesMade { get; set; }

    /// <summary><c>compared</c>: answers first ruled on two copies or more.</summary>
    [ToString]
    public int Compared { get; set; }

    /// <summary><c>agreements</c>: of those, the ones whose copies agreed.</summary>
    [ToString]
    public int Agreements { get; set; }

    /// <summary><c>disagreements</c>: of those, the ones whose copies did not.</summary>
    [ToString]
    public int Disagreements { get; set; }

    /// <summary><c>dispute_causes</c>: why the disputes went, by cause.</summary>
    public List<ProofCountData> DisputeCauses { get; set; } = [];

    /// <summary><c>lies</c>: completed copies against the settled answer.</summary>
    [ToString]
    public int Lies { get; set; }

    /// <summary><c>items_with_lies</c> of a <c>check</c>, <c>verifications_with_lies</c> of a <c>replay</c>.</summary>
    [ToString]
    public int WithLies { get; set; }

    /// <summary><c>execution_failures</c>: copies that did not complete, by execution; never lies.</summary>
    public List<ProofCountData> ExecutionFailures { get; set; } = [];

    /// <summary><c>repairs_by_reason</c>: what the repair round sent out again, by why.</summary>
    public List<ProofCountData> RepairsByReason { get; set; } = [];

    /// <summary><c>rejected</c>: the results the host refused, by why.</summary>
    public List<ProofCountData> Rejected { get; set; } = [];

    /// <summary><c>node_faults_by_code</c>: the packages a node could not work on, by its fault.</summary>
    public List<ProofCountData> NodeFaults { get; set; } = [];

    /// <summary><c>results_bound</c>: results the platform bound to their package.</summary>
    [ToString]
    public int ResultsBound { get; set; }

    /// <summary><c>results_unbound</c>: results it did not.</summary>
    [ToString]
    public int ResultsUnbound { get; set; }

    /// <summary><c>replay</c>: copies whose pre-check verdict or counts differ from the settled ones.</summary>
    [ToString]
    public int PrecheckDisagreements { get; set; }

    /// <summary><c>check</c>: whether the machines that made one challenge's export gave different ones; a <c>replay</c>'s steps say it.</summary>
    [ToString]
    public bool ChallengeExportsDisagree { get; set; }

    /// <summary><c>fan_outs</c>: every fan-out, in the order it ran.</summary>
    public List<ProofFanOutData> FanOuts { get; set; } = [];

    /// <summary><c>disputes</c>: every dispute.</summary>
    public List<ProofDisputeData> Disputes { get; set; } = [];

    #endregion
}
