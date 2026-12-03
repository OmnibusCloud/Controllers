using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// What a <c>replay</c>'s manifest, project blob, challenge and options come to before anything is sent
/// to a node (<c>proof.replayPreflight@1</c>, script <c>ProofReplayPreflight</c>): the host's bounded
/// checks only. It reads the manifest, the blob's size and digest, the export's first line and the
/// challenge, never the export itself; the full pre-check runs on the nodes, before any kernel.
/// <para>
/// Published into the platform's job document vocabulary as <c>proof.replayPreflight@1</c>: an
/// application that is not .NET reads a <c>replay</c> preflight as a document of this type.
/// </para>
/// </summary>
[JobDocumentContract("proof.replayPreflight@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofReplayPreflightData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayPreflightData other)
            return false;

        return Runnable.Is(other.Runnable)
               && Form.Is(other.Form)
               && Stages.Is(other.Stages)
               && ManifestProblems.Is(other.ManifestProblems)
               && BlobBytes.Is(other.BlobBytes)
               && BlobSha256Matches.Is(other.BlobSha256Matches)
               && MetaLine.Is(other.MetaLine)
               && ChallengeRefusals.Is(other.ChallengeRefusals)
               && OptionProblems.Is(other.OptionProblems)
               && Theorems.Is(other.Theorems)
               && PermittedAxioms.Is(other.PermittedAxioms)
               && AllowNative.Is(other.AllowNative)
               && ProfileId.Is(other.ProfileId)
               && ProfileState.Is(other.ProfileState)
               && Caps.Is(other.Caps)
               && Messages.Is(other.Messages);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayPreflightData Clone()
    {
        return new ProofReplayPreflightData
        {
            Runnable = Runnable,
            Form = Form,
            Stages = Stages,
            ManifestProblems = [.. ManifestProblems],
            BlobBytes = BlobBytes,
            BlobSha256Matches = BlobSha256Matches,
            MetaLine = MetaLine,
            ChallengeRefusals = [.. ChallengeRefusals.Select(item => item.Clone())],
            OptionProblems = [.. OptionProblems],
            Theorems = [.. Theorems],
            PermittedAxioms = [.. PermittedAxioms],
            AllowNative = AllowNative,
            ProfileId = ProfileId,
            ProfileState = ProfileState,
            Caps = [.. Caps.Select(item => item.Clone())],
            Messages = [.. Messages]
        };
    }

    #endregion

    #region Properties

    /// <summary>
    /// Whether a run would start: the manifest, the blob, the meta line, the challenge and the options
    /// pass.
    /// </summary>
    [ToString]
    [MemoryPackOrder(0)]
    public bool Runnable { get; set; }

    /// <summary>The manifest's form; null when the manifest has none that can be read.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public ProofForm? Form { get; set; }

    /// <summary>The stages the run would take.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public ProofStages Stages { get; set; }

    /// <summary>Fixed sentences, one a broken rule of the manifest.</summary>
    [MemoryPackOrder(3)]
    public List<string> ManifestProblems { get; set; } = [];

    /// <summary>The project blob's size in bytes.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public long BlobBytes { get; set; }

    /// <summary>Whether the project blob's size and SHA-256 are the manifest's.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public bool BlobSha256Matches { get; set; }

    /// <summary>The export's first line as read: the exporter and the versions.</summary>
    [MemoryPackOrder(6)]
    public string MetaLine { get; set; } = "";

    /// <summary>The sanitizer's refusals of the challenge's modules.</summary>
    [MemoryPackOrder(7)]
    public List<ProofRefusalData> ChallengeRefusals { get; set; } = [];

    /// <summary>
    /// The option table's sentences, one an option out of range (<see
    /// cref="ProofReplayOptionsRules.Check"/>).
    /// </summary>
    [MemoryPackOrder(8)]
    public List<string> OptionProblems { get; set; } = [];

    /// <summary>The main theorems.</summary>
    [MemoryPackOrder(9)]
    public List<string> Theorems { get; set; } = [];

    /// <summary>The axiom policy's names.</summary>
    [MemoryPackOrder(10)]
    public List<string> PermittedAxioms { get; set; } = [];

    /// <summary>Whether native-evaluation axioms are permitted.</summary>
    [ToString]
    [MemoryPackOrder(11)]
    public bool AllowNative { get; set; }

    /// <summary>The revision's profile id: a label.</summary>
    [ToString]
    [MemoryPackOrder(12)]
    public string ProfileId { get; set; } = "";

    /// <summary>Where the profile comes from; null when the manifest has no revision that can be read.</summary>
    [ToString]
    [MemoryPackOrder(13)]
    public ProofProfileState? ProfileState { get; set; }

    /// <summary>Per verification, its cap: resolved, or pending until its artifacts exist.</summary>
    [MemoryPackOrder(14)]
    public List<ProofCapData> Caps { get; set; } = [];

    /// <summary>Fixed sentences.</summary>
    [MemoryPackOrder(15)]
    public List<string> Messages { get; set; } = [];

    #endregion
}
