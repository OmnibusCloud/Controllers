using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// One round of a <c>replay</c> as the ledger keeps it: its word, the copies a package was asked for, the packages it
/// sent, and once it is taken in the answers it took, the results it refused by word, the nodes' faults by code, and
/// how many copies brought nothing back. A round the host refused to send (the caps past the ceilings) says so.
/// </summary>
[MemoryPackable]
// Written and read by the server alone, in one version of the controller (a ledger names it, and another version
// does not read it); the explicit orders keep the layout apart from the order of the text.
internal sealed partial class ProofReplayRoundData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayRoundData other)
            return false;

        return Word.Is(other.Word)
               && Copies.Is(other.Copies)
               && Refusal.Is(other.Refusal)
               && Taken.Is(other.Taken)
               && Packages.Is(other.Packages)
               && Answers.Is(other.Answers)
               && Rejected.Is(other.Rejected)
               && Faults.Is(other.Faults)
               && Lost.Is(other.Lost);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayRoundData Clone()
    {
        return new ProofReplayRoundData
        {
            Word = Word,
            Copies = Copies,
            Refusal = Refusal,
            Taken = Taken,
            Packages = [.. Packages.Select(package => package.Clone())],
            Answers = [.. Answers.Select(answer => answer.Clone())],
            Rejected = [.. Rejected.Select(count => count.Clone())],
            Faults = [.. Faults.Select(count => count.Clone())],
            Lost = Lost
        };
    }

    #endregion

    #region Properties

    /// <summary>The round's word in the script.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Word { get; set; } = "";

    /// <summary>The copies a package was asked for.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public int Copies { get; set; }

    /// <summary>A refusal of the host's own that kept the round from being sent (<c>cap_over_ceiling</c>); empty otherwise.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Refusal { get; set; } = "";

    /// <summary>Whether what came back was taken in.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public bool Taken { get; set; }

    /// <summary>The packages it sent, in the plan's order.</summary>
    [MemoryPackOrder(4)]
    public List<ProofReplayPackageRecordData> Packages { get; set; } = [];

    /// <summary>The answers it took in, in an order of their content.</summary>
    [MemoryPackOrder(5)]
    public List<ProofReplayCopyData> Answers { get; set; } = [];

    /// <summary>The results it refused, by word.</summary>
    [MemoryPackOrder(6)]
    public List<ProofCountData> Rejected { get; set; } = [];

    /// <summary>The nodes' faults, by code: copies a node did not work on.</summary>
    [MemoryPackOrder(7)]
    public List<ProofCountData> Faults { get; set; } = [];

    /// <summary>The copies asked for that brought nothing back.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public int Lost { get; set; }

    #endregion
}
