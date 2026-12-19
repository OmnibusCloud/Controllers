using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// What a node answers when it is asked to make a profile ready ahead of a run: whether it holds what its
/// machine can use, what that is, and what it took. Numbers, versions and fixed words: nothing here names
/// the machine or a folder of it.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
public sealed partial class ProofPreparationData : ModelBase
{
    #region Constants

    /// <summary>Everything is held: proofs are checked and confirmed here.</summary>
    public const string PROFILE = "profile";

    /// <summary>The toolchain is held: proofs are confirmed here.</summary>
    public const string TOOLCHAIN = "toolchain";

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofPreparationData other)
            return false;

        return ProfileId.Is(other.ProfileId)
               && Prepared.Is(other.Prepared)
               && FaultCode.Is(other.FaultCode)
               && FaultMessage.Is(other.FaultMessage)
               && FetchedBytes.Is(other.FetchedBytes)
               && Seconds.Is(other.Seconds, tolerance)
               && Steps.Is(other.Steps)
               && CheckDegree.Is(other.CheckDegree)
               && DegreeReason.Is(other.DegreeReason);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofPreparationData Clone()
    {
        return new ProofPreparationData
        {
            ProfileId = ProfileId,
            Prepared = Prepared,
            FaultCode = FaultCode,
            FaultMessage = FaultMessage,
            FetchedBytes = FetchedBytes,
            Seconds = Seconds,
            Steps = [.. Steps.Select(item => item.Clone())],
            CheckDegree = CheckDegree,
            DegreeReason = DegreeReason
        };
    }

    #endregion

    #region Properties

    /// <summary>The profile's id.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string ProfileId { get; set; } = "";

    /// <summary>What is held: <c>profile</c> (everything), <c>toolchain</c> (enough to confirm, on a machine that cannot hold the library), <c>none</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Prepared { get; set; } = "";

    /// <summary>Empty when it is held; else why not, one of the node faults.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string FaultCode { get; set; } = "";

    /// <summary>The sentence that goes with the fault, in fixed words.</summary>
    [MemoryPackOrder(3)]
    public string FaultMessage { get; set; } = "";

    /// <summary>The bytes taken from the network; 0 when everything was held.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public long FetchedBytes { get; set; }

    /// <summary>The seconds in all, the waiting for another preparation among them.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public double Seconds { get; set; }

    /// <summary>The steps, in order; none when everything was held.</summary>
    [MemoryPackOrder(6)]
    public List<ProofPreparationStepData> Steps { get; set; } = [];

    /// <summary>How many Lean processes of the profile the machine runs at once, by its figures now.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public int CheckDegree { get; set; }

    /// <summary>Why, in the documents' word.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public string DegreeReason { get; set; } = "";

    #endregion
}
