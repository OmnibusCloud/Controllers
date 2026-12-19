using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model.Manifest;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The submitter's declaration of what was built (<c>proof-replay-manifest/1</c>, a blob): the form,
/// the Lean build, the Mathlib revision, the project as declared, the main theorems, and the export or
/// the compiled files. Everything in it is declared; nothing is fetched or built from it. Exactly one
/// of <see cref="Export"/> and <see cref="Compiled"/> is there, as <see cref="Form"/> says.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofReplayManifestData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayManifestData other)
            return false;

        return Form.Is(other.Form)
               && Lean.Is(other.Lean)
               && LeanGithash.Is(other.LeanGithash)
               && Mathlib.Is(other.Mathlib)
               && Project.Check(other.Project)
               && Theorems.Is(other.Theorems)
               && Export.Check(other.Export)
               && Compiled.Check(other.Compiled)
               && Sources.Check(other.Sources);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayManifestData Clone()
    {
        return new ProofReplayManifestData
        {
            Form = Form,
            Lean = Lean,
            LeanGithash = LeanGithash,
            Mathlib = Mathlib,
            Project = Project.Clone(),
            Theorems = [.. Theorems],
            Export = Export?.Clone(),
            Compiled = Compiled?.Clone(),
            Sources = Sources?.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary><c>form</c>: <c>export</c> or <c>compiled</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Form { get; set; } = "";

    /// <summary>
    /// <c>lean</c>: the project's Lean version, 4.35.0 or later (<c>-rcN</c> allowed); the export's meta
    /// line says the same.
    /// </summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Lean { get; set; } = "";

    /// <summary><c>lean_githash</c>: the Lean build's commit, 40 hexadecimal digits.</summary>
    [MemoryPackOrder(2)]
    public string LeanGithash { get; set; } = "";

    /// <summary><c>mathlib</c>: the project's Mathlib commit, 40 hexadecimal digits; it selects the profile.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Mathlib { get; set; } = "";

    /// <summary><c>project</c>: the project as the submitter declares it; never fetched or built.</summary>
    [MemoryPackOrder(4)]
    public ProofReplayManifestProjectData Project { get; set; } = new();

    /// <summary><c>theorems</c>: the main theorems, namespace included, 1 to 64, unique.</summary>
    [MemoryPackOrder(5)]
    public List<string> Theorems { get; set; } = [];

    /// <summary><c>export</c>: the export form's blob and the export it holds; null in the compiled form.</summary>
    [MemoryPackOrder(6)]
    public ProofReplayManifestExportData? Export { get; set; }

    /// <summary><c>compiled</c>: the compiled form's archive and its modules; null in the export form.</summary>
    [MemoryPackOrder(7)]
    public ProofReplayManifestCompiledData? Compiled { get; set; }

    /// <summary><c>sources</c>: a blob of the sources for readers, never built; null when none was given.</summary>
    [MemoryPackOrder(8)]
    public ProofReplayManifestSourcesData? Sources { get; set; }

    #endregion
}
