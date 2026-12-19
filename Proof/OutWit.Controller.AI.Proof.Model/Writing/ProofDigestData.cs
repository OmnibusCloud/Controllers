using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>A blob a run read, by its SHA-256 and its size.</summary>
public sealed class ProofDigestData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofDigestData other)
            return false;

        return Sha256.Is(other.Sha256)
               && Bytes.Is(other.Bytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofDigestData Clone()
    {
        return new ProofDigestData
        {
            Sha256 = Sha256,
            Bytes = Bytes
        };
    }

    #endregion

    #region Properties

    /// <summary><c>sha256</c>: 64 lower-case hexadecimal digits.</summary>
    [ToString]
    public string Sha256 { get; set; } = "";

    /// <summary><c>bytes</c>.</summary>
    [ToString]
    public long Bytes { get; set; }

    #endregion
}
