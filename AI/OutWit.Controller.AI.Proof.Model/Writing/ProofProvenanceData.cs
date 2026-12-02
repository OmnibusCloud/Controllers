using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// What a run ran with that its other data do not say: the controller's and the model package's
/// versions, the kernels, the sandbox words its copies used, and the inputs it read (a <c>check</c>:
/// the item set's bytes read, their SHA-256 and the rows; a <c>replay</c>: the manifest, the challenge
/// and the project blob). A host-side value: it never travels.
/// </summary>
public sealed class ProofProvenanceData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofProvenanceData other)
            return false;

        return Controller.Is(other.Controller)
               && Model.Is(other.Model)
               && Kernels.Is(other.Kernels)
               && Sandboxes.Is(other.Sandboxes)
               && BytesRead.Is(other.BytesRead)
               && BytesReadSha256.Is(other.BytesReadSha256)
               && Rows.Is(other.Rows)
               && Manifest.Check(other.Manifest)
               && Challenge.Check(other.Challenge)
               && Project.Check(other.Project);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofProvenanceData Clone()
    {
        return new ProofProvenanceData
        {
            Controller = Controller,
            Model = Model,
            Kernels = [.. Kernels.Select(item => item.Clone())],
            Sandboxes = [.. Sandboxes],
            BytesRead = BytesRead,
            BytesReadSha256 = BytesReadSha256,
            Rows = Rows,
            Manifest = Manifest?.Clone(),
            Challenge = Challenge?.Clone(),
            Project = Project?.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary>The controller's version.</summary>
    [ToString]
    public string Controller { get; set; } = "";

    /// <summary>The model package's version.</summary>
    [ToString]
    public string Model { get; set; } = "";

    /// <summary>The kernels the run's verifications ran.</summary>
    public List<ProofKernelData> Kernels { get; set; } = [];

    /// <summary>The sandbox words the run's copies used.</summary>
    public List<string> Sandboxes { get; set; } = [];

    /// <summary>
    /// <c>check</c>: the bytes of the item set read (the whole set, or up to the row that crossed a
    /// limit).
    /// </summary>
    [ToString]
    public long BytesRead { get; set; }

    /// <summary><c>check</c>: the SHA-256 of those bytes.</summary>
    [ToString]
    public string BytesReadSha256 { get; set; } = "";

    /// <summary><c>check</c>: the rows the set's reader read.</summary>
    [ToString]
    public int Rows { get; set; }

    /// <summary><c>replay</c>: the manifest's document; null in a <c>check</c>.</summary>
    public ProofDigestData? Manifest { get; set; }

    /// <summary><c>replay</c>: the challenge's document; null in a <c>check</c>.</summary>
    public ProofDigestData? Challenge { get; set; }

    /// <summary><c>replay</c>: the project blob as uploaded; null in a <c>check</c>.</summary>
    public ProofDigestData? Project { get; set; }

    #endregion
}
