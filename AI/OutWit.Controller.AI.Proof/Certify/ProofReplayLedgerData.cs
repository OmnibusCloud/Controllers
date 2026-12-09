using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The ledger of a <c>replay</c>, the one thing the server's activities of a run hand to each other: what the run was
/// given, the revision's profile once two machines agreed on it, every round in the order of a run with its packages
/// and what came back, and once it is certified, its four documents and nothing else.
/// </summary>
[MemoryPackable]
// Written and read by the server alone, in one version of the controller (a ledger names it, and another version
// does not read it); the explicit orders keep the layout apart from the order of the text.
internal sealed partial class ProofReplayLedgerData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayLedgerData other)
            return false;

        return Version.Is(other.Version)
               && Inputs.Check(other.Inputs)
               && Profile.Check(other.Profile)
               && ProfileData.Check(other.ProfileData)
               && Rounds.Is(other.Rounds)
               && Documents.Is(other.Documents);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayLedgerData Clone()
    {
        return new ProofReplayLedgerData
        {
            Version = Version,
            Inputs = Inputs.Clone(),
            Profile = Profile?.Clone(),
            ProfileData = ProfileData?.Clone(),
            Rounds = [.. Rounds.Select(round => round.Clone())],
            Documents = [.. Documents.Select(document => document.Clone())]
        };
    }

    #endregion

    #region Properties

    /// <summary>The version of the controller that wrote it.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Version { get; set; } = "";

    /// <summary>What the run was given.</summary>
    [MemoryPackOrder(1)]
    public ProofReplayInputsData Inputs { get; set; } = new();

    /// <summary>The revision's profile as the packages name it, once two machines agreed on it; null when the revision is the <c>check</c> profile's or it did not settle.</summary>
    [MemoryPackOrder(2)]
    public ProofReplayProfileData? Profile { get; set; }

    /// <summary>The settled profile's document; null as <see cref="Profile"/>.</summary>
    [MemoryPackOrder(3)]
    public ProofProfileData? ProfileData { get; set; }

    /// <summary>The rounds planned so far, in the order of a run.</summary>
    [MemoryPackOrder(4)]
    public List<ProofReplayRoundData> Rounds { get; set; } = [];

    /// <summary>The documents of a certified run: the certificate, the report, the integrity document and the provenance; none before.</summary>
    [MemoryPackOrder(5)]
    public List<ProofLedgerDocumentData> Documents { get; set; } = [];

    #endregion
}
