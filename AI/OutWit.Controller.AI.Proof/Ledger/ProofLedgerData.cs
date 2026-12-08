using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Ledger;

/// <summary>
/// The ledger of a <c>check</c> run, the one thing the server's activities hand to each other: the set, the options
/// as resolved, what every fan-out so far came to, and the seed of the samples once the repairs are in. A settled
/// run's ledger names its four documents and no fan-out any more.
/// </summary>
[MemoryPackable]
// Written and read by the server alone, in one version of the controller (a ledger names it, and another version
// does not read it); the explicit orders keep the layout apart from the order of the text.
internal sealed partial class ProofLedgerData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofLedgerData other)
            return false;

        return Version.Is(other.Version)
               && ItemsBlobId.Is(other.ItemsBlobId)
               && Options.Check(other.Options)
               && Seed.Is(other.Seed)
               && Sections.Is(other.Sections)
               && Documents.Is(other.Documents);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofLedgerData Clone()
    {
        return new ProofLedgerData
        {
            Version = Version,
            ItemsBlobId = ItemsBlobId,
            Options = Options.Clone(),
            Seed = Seed,
            Sections = [.. Sections.Select(item => item.Clone())],
            Documents = [.. Documents.Select(item => item.Clone())]
        };
    }

    #endregion

    #region Properties

    /// <summary>The version of the controller that wrote it.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Version { get; set; } = "";

    /// <summary>The item set.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public Guid ItemsBlobId { get; set; }

    /// <summary>The run's options, the defaults filled in.</summary>
    [MemoryPackOrder(2)]
    public ProofCheckOptionsData Options { get; set; } = new();

    /// <summary>
    /// The seed of the samples, 64 hexadecimal digits; empty until the repairs are in, so that no node can know
    /// before it answers which of its rows will be looked at again.
    /// </summary>
    [MemoryPackOrder(3)]
    public string Seed { get; set; } = "";

    /// <summary>The fan-outs taken in, in the order of a run.</summary>
    [MemoryPackOrder(4)]
    public List<ProofLedgerSectionData> Sections { get; set; } = [];

    /// <summary>The documents of a settled run; none before.</summary>
    [MemoryPackOrder(5)]
    public List<ProofLedgerDocumentData> Documents { get; set; } = [];

    #endregion
}
