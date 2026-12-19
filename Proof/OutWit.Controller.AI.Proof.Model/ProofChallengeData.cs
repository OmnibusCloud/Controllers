using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model.Challenge;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The trusted statement of a <c>replay</c> (<c>proof-challenge/1</c>, a blob), the job owner's: who
/// the job says wrote it, the catalogue entry it was taken from, its modules in elaboration order, the
/// theorems it declares with <c>sorry</c>, the Lean options and the thread stack it is elaborated with,
/// and the SHA-256 of the document's bytes. It travels apart from the manifest because its author may
/// not be the submitter.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofChallengeData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofChallengeData other)
            return false;

        return Source.Is(other.Source)
               && Catalogue.Check(other.Catalogue)
               && Modules.Is(other.Modules)
               && Theorems.Is(other.Theorems)
               && Options.Is(other.Options)
               && ThreadStackKb.Is(other.ThreadStackKb)
               && Sha256.Is(other.Sha256);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofChallengeData Clone()
    {
        return new ProofChallengeData
        {
            Source = Source,
            Catalogue = Catalogue?.Clone(),
            Modules = [.. Modules.Select(item => item.Clone())],
            Theorems = [.. Theorems],
            Options = [.. Options.Select(item => item.Clone())],
            ThreadStackKb = ThreadStackKb,
            Sha256 = Sha256
        };
    }

    #endregion

    #region Properties

    /// <summary><c>source</c>: <c>job_owner</c>, <c>submitter</c> or <c>catalogue</c>, as the job says.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Source { get; set; } = "";

    /// <summary><c>catalogue</c>: the entry, for <c>source: catalogue</c> only; null otherwise.</summary>
    [MemoryPackOrder(1)]
    public ProofChallengeCatalogueData? Catalogue { get; set; }

    /// <summary><c>modules</c>: 1 to 16, in elaboration order, names unique.</summary>
    [MemoryPackOrder(2)]
    public List<ProofChallengeModuleData> Modules { get; set; } = [];

    /// <summary>
    /// <c>theorems</c>: the theorems the challenge declares with <c>sorry</c>, 1 to 64, unique; the
    /// manifest's.
    /// </summary>
    [MemoryPackOrder(3)]
    public List<string> Theorems { get; set; } = [];

    /// <summary>
    /// <c>options</c>: the Lean options the challenge is elaborated with, from an allow-list, in the
    /// document's order.
    /// </summary>
    [MemoryPackOrder(4)]
    public List<ProofChallengeOptionData> Options { get; set; } = [];

    /// <summary><c>thread_stack_kb</c>: Lean's thread stack in KB, at most 1,048,576; null: Lean's own.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public long? ThreadStackKb { get; set; }

    /// <summary>The SHA-256 of the challenge document's bytes.</summary>
    [MemoryPackOrder(6)]
    public string Sha256 { get; set; } = "";

    #endregion
}
