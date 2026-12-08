using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// What an item set and a <c>check</c> run's options come to before anything is sent to a node
/// (<c>proof.checkPreflight@1</c>, script <c>ProofPreflight</c>): the set read as a run reads it, the
/// options checked and stated as numbers, the challenge keys, a nominal bound of the candidates' own
/// budgets (never an estimate of the job's time), and the packages a run would make. Small whatever the
/// set: the refusals are counted by code and the first <see cref="MAX_REFUSALS"/> are kept in full.
/// <para>
/// Published into the platform's job document vocabulary as <c>proof.checkPreflight@1</c>: an
/// application that is not .NET reads a <c>check</c> preflight as a document of this type.
/// </para>
/// </summary>
[JobDocumentContract("proof.checkPreflight@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCheckPreflightData : ModelBase
{
    #region Constants

    /// <summary>The most refusals a preflight keeps in full; the rest are counted by code.</summary>
    public const int MAX_REFUSALS = 100;

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCheckPreflightData other)
            return false;

        return Runnable.Is(other.Runnable)
               && Rows.Is(other.Rows)
               && Accepted.Is(other.Accepted)
               && Refused.Is(other.Refused)
               && BytesRead.Is(other.BytesRead)
               && BytesReadSha256.Is(other.BytesReadSha256)
               && Challenges.Is(other.Challenges)
               && RefusalCodes.Is(other.RefusalCodes)
               && Refusals.Is(other.Refusals)
               && OptionProblems.Is(other.OptionProblems)
               && Profile.Is(other.Profile)
               && MaxHeartbeats.Is(other.MaxHeartbeats)
               && HardCapSeconds.Is(other.HardCapSeconds)
               && PermittedAxioms.Is(other.PermittedAxioms)
               && AllowNative.Is(other.AllowNative)
               && Confirm.Is(other.Confirm)
               && ConfirmRate.Is(other.ConfirmRate, tolerance)
               && RecheckRate.Is(other.RecheckRate, tolerance)
               && NominalCheckBoundSeconds.Is(other.NominalCheckBoundSeconds)
               && Packages.Is(other.Packages)
               && ItemsPerPackage.Is(other.ItemsPerPackage)
               && Messages.Is(other.Messages);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCheckPreflightData Clone()
    {
        return new ProofCheckPreflightData
        {
            Runnable = Runnable,
            Rows = Rows,
            Accepted = Accepted,
            Refused = Refused,
            BytesRead = BytesRead,
            BytesReadSha256 = BytesReadSha256,
            Challenges = Challenges,
            RefusalCodes = [.. RefusalCodes.Select(item => item.Clone())],
            Refusals = [.. Refusals.Select(item => item.Clone())],
            OptionProblems = [.. OptionProblems],
            Profile = Profile,
            MaxHeartbeats = MaxHeartbeats,
            HardCapSeconds = HardCapSeconds,
            PermittedAxioms = [.. PermittedAxioms],
            AllowNative = AllowNative,
            Confirm = Confirm,
            ConfirmRate = ConfirmRate,
            RecheckRate = RecheckRate,
            NominalCheckBoundSeconds = NominalCheckBoundSeconds,
            Packages = Packages,
            ItemsPerPackage = ItemsPerPackage,
            Messages = [.. Messages]
        };
    }

    #endregion

    #region Properties

    /// <summary>Whether a run would start: the options in range, the profile the controller's, an item in the set.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public bool Runnable { get; set; }

    /// <summary>The rows of the set, taken and refused.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public int Rows { get; set; }

    /// <summary>The rows taken.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int Accepted { get; set; }

    /// <summary>The rows refused.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int Refused { get; set; }

    /// <summary>The bytes of the set read: the whole set, or up to the row that crossed a limit.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public long BytesRead { get; set; }

    /// <summary>The SHA-256 of those bytes.</summary>
    [MemoryPackOrder(5)]
    public string BytesReadSha256 { get; set; } = "";

    /// <summary>Distinct challenge keys, each elaborated and exported once.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public int Challenges { get; set; }

    /// <summary>Refused items by code.</summary>
    [MemoryPackOrder(7)]
    public List<ProofCountData> RefusalCodes { get; set; } = [];

    /// <summary>The first refusals in full.</summary>
    [MemoryPackOrder(8)]
    public List<ProofRefusalData> Refusals { get; set; } = [];

    /// <summary>The option table's sentences, one an option out of range.</summary>
    [MemoryPackOrder(9)]
    public List<string> OptionProblems { get; set; } = [];

    /// <summary>The profile, as the run would use it.</summary>
    [ToString]
    [MemoryPackOrder(10)]
    public string Profile { get; set; } = "";

    /// <summary>The budget of an item, as a number.</summary>
    [ToString]
    [MemoryPackOrder(11)]
    public long MaxHeartbeats { get; set; }

    /// <summary>The wall cap of an item, as a number.</summary>
    [ToString]
    [MemoryPackOrder(12)]
    public int HardCapSeconds { get; set; }

    /// <summary>The axiom policy's names.</summary>
    [MemoryPackOrder(13)]
    public List<string> PermittedAxioms { get; set; } = [];

    /// <summary>Whether native-evaluation axioms are permitted.</summary>
    [ToString]
    [MemoryPackOrder(14)]
    public bool AllowNative { get; set; }

    /// <summary>Which accepted items are confirmed.</summary>
    [ToString]
    [MemoryPackOrder(15)]
    public ProofConfirm Confirm { get; set; }

    /// <summary>The share confirmed with <c>sample</c>.</summary>
    [ToString]
    [MemoryPackOrder(16)]
    public double ConfirmRate { get; set; }

    /// <summary>The share of the items settled on one machine's word checked again, accepted ones and others apart.</summary>
    [ToString]
    [MemoryPackOrder(17)]
    public double RecheckRate { get; set; }

    /// <summary>
    /// The taken items and, twice each, the most items the samples check again, times the hard cap: a nominal bound
    /// of the candidates' own budgets only, not an estimate of the job's time; it leaves out the profile's fetch, the
    /// challenge exports, retries, the accepted items re-checked for an export they share, confirmations and disputes.
    /// </summary>
    [ToString]
    [MemoryPackOrder(18)]
    public long NominalCheckBoundSeconds { get; set; }

    /// <summary>The packages a run would make.</summary>
    [ToString]
    [MemoryPackOrder(19)]
    public int Packages { get; set; }

    /// <summary>The items of the largest of them.</summary>
    [ToString]
    [MemoryPackOrder(20)]
    public int ItemsPerPackage { get; set; }

    /// <summary>Fixed sentences.</summary>
    [MemoryPackOrder(21)]
    public List<string> Messages { get; set; } = [];

    #endregion
}
