using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// How a reader checks a certificate alone: the comparator's and the second kernel's configurations,
/// the toolchains, the machine-readable recipe the commands are derived from, the commands, and the
/// sentences on the artifacts and on running a stranger's files.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateRecheckData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateRecheckData other)
            return false;

        return ComparatorConfig.Check(other.ComparatorConfig)
               && NanodaConfig.Check(other.NanodaConfig)
               && Toolchains.Is(other.Toolchains)
               && Recipe.Is(other.Recipe)
               && Commands.Is(other.Commands)
               && Artifacts.Is(other.Artifacts)
               && Warning.Is(other.Warning)
               && MeasuredSeconds.Is(other.MeasuredSeconds, tolerance);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateRecheckData Clone()
    {
        return new ProofCertificateRecheckData
        {
            ComparatorConfig = ComparatorConfig.Clone(),
            NanodaConfig = NanodaConfig.Clone(),
            Toolchains = [.. Toolchains.Select(item => item.Clone())],
            Recipe = Recipe == null ? null : [.. Recipe.Select(item => item.Clone())],
            Commands = [.. Commands],
            Artifacts = Artifacts,
            Warning = Warning,
            MeasuredSeconds = MeasuredSeconds
        };
    }

    #endregion

    #region Properties

    /// <summary><c>comparator_config</c>.</summary>
    [MemoryPackOrder(0)]
    public ProofCertificateComparatorData ComparatorConfig { get; set; } = new();

    /// <summary><c>nanoda_config</c>.</summary>
    [MemoryPackOrder(1)]
    public ProofCertificateNanodaData NanodaConfig { get; set; } = new();

    /// <summary><c>toolchains</c>: the revision's and the pinned one.</summary>
    [MemoryPackOrder(2)]
    public List<ProofCertificateArchiveData> Toolchains { get; set; } = [];

    /// <summary><c>recipe</c>; null for a fast-only or a failed certificate.</summary>
    [MemoryPackOrder(3)]
    public List<ProofCertificateRecipeStepData>? Recipe { get; set; }

    /// <summary><c>commands</c>: derived from the recipe; empty without one.</summary>
    [MemoryPackOrder(4)]
    public List<string> Commands { get; set; } = [];

    /// <summary><c>artifacts</c>: a fixed sentence.</summary>
    [MemoryPackOrder(5)]
    public string Artifacts { get; set; } = "";

    /// <summary><c>warning</c>: a fixed sentence.</summary>
    [MemoryPackOrder(6)]
    public string Warning { get; set; } = "";

    /// <summary><c>measured_seconds</c>: the comparator's slowest copy; null when it has none.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public double? MeasuredSeconds { get; set; }

    #endregion
}
