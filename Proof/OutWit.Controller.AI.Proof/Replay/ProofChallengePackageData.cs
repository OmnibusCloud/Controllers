using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Challenge;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What <c>Proof.ChallengeExport</c> is given for a <c>replay</c>: the trusted statement (its modules in elaboration
/// order under their names, the options and the thread stack it is elaborated with), the revision's profile it is
/// elaborated on (or none, when the revision is the <c>check</c> profile's), the manifest's Lean and Mathlib, the main
/// theorems and the axiom policy the export carries, and the caps. Two copies of one package run on two different
/// machines, and their exports must be the same bytes.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
public sealed partial class ProofChallengePackageData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofChallengePackageData other)
            return false;

        return Ticket.Is(other.Ticket)
               && RequiredControllerVersion.Is(other.RequiredControllerVersion)
               && Profile.Check(other.Profile)
               && Lean.Is(other.Lean)
               && LeanGithash.Is(other.LeanGithash)
               && Mathlib.Is(other.Mathlib)
               && Modules.Is(other.Modules)
               && Options.Is(other.Options)
               && ThreadStackKb.Is(other.ThreadStackKb)
               && Theorems.Is(other.Theorems)
               && PermittedAxioms.Is(other.PermittedAxioms)
               && AllowNative.Is(other.AllowNative)
               && Caps.Check(other.Caps);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofChallengePackageData Clone()
    {
        return new ProofChallengePackageData
        {
            Ticket = Ticket,
            RequiredControllerVersion = RequiredControllerVersion,
            Profile = Profile?.Clone(),
            Lean = Lean,
            LeanGithash = LeanGithash,
            Mathlib = Mathlib,
            Modules = [.. Modules.Select(module => module.Clone())],
            Options = [.. Options.Select(option => option.Clone())],
            ThreadStackKb = ThreadStackKb,
            Theorems = [.. Theorems],
            PermittedAxioms = [.. PermittedAxioms],
            AllowNative = AllowNative,
            Caps = Caps?.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary>The package's ticket: 16 random bytes as 32 lower-case hex characters. Never written to a document.</summary>
    [MemoryPackOrder(0)]
    public string Ticket { get; set; } = "";

    /// <summary>The version of the controller the job runs on; a node on another version refuses the package.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string RequiredControllerVersion { get; set; } = "";

    /// <summary>The revision's replay profile; null when the revision is the <c>check</c> profile's.</summary>
    [MemoryPackOrder(2)]
    public ProofProfileRefData? Profile { get; set; }

    /// <summary>The manifest's Lean version: the revision's toolchain elaborates the challenge, and the export's first line names it.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Lean { get; set; } = "";

    /// <summary>The manifest's Lean build.</summary>
    [MemoryPackOrder(4)]
    public string LeanGithash { get; set; } = "";

    /// <summary>The manifest's Mathlib commit: the profile's revision.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Mathlib { get; set; } = "";

    /// <summary>The challenge's modules in elaboration order, each with its name, its text and the SHA-256 of the text.</summary>
    [MemoryPackOrder(6)]
    public List<ProofChallengeModuleData> Modules { get; set; } = [];

    /// <summary>The Lean options the challenge is elaborated with, from the allow-list.</summary>
    [MemoryPackOrder(7)]
    public List<ProofChallengeOptionData> Options { get; set; } = [];

    /// <summary>Lean's thread stack in KB (<c>--tstack</c>); null: Lean's own.</summary>
    [MemoryPackOrder(8)]
    public long? ThreadStackKb { get; set; }

    /// <summary>The main theorems, in the manifest's order: the export carries them.</summary>
    [MemoryPackOrder(9)]
    public List<string> Theorems { get; set; } = [];

    /// <summary>The axioms an accepted proof may use; the export carries them as the comparator's does.</summary>
    [MemoryPackOrder(10)]
    public List<string> PermittedAxioms { get; set; } = [];

    /// <summary>Whether native-evaluation axioms are permitted.</summary>
    [ToString]
    [MemoryPackOrder(11)]
    public bool AllowNative { get; set; }

    /// <summary>The caps of each process's tree and the wall-clock of the whole copy; null: the controller's own.</summary>
    [MemoryPackOrder(12)]
    public ProofCapsData? Caps { get; set; }

    #endregion
}
