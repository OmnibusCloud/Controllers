using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// What the report of a <c>check</c> run says that neither its rows nor its options hold: the seed its samples were
/// drawn with, and the bytes it moved, as far as the server knows them. What a machine moved whose answer never came
/// is not among them, and the size of an export is what the machine said that made it.
/// </summary>
public sealed class ProofCheckRunData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCheckRunData other)
            return false;

        return SampleSeed.Is(other.SampleSeed)
               && PackageBytes.Is(other.PackageBytes)
               && ResultBytes.Is(other.ResultBytes)
               && UploadedBytes.Is(other.UploadedBytes)
               && DownloadedBytes.Is(other.DownloadedBytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCheckRunData Clone()
    {
        return new ProofCheckRunData
        {
            SampleSeed = SampleSeed,
            PackageBytes = PackageBytes,
            ResultBytes = ResultBytes,
            UploadedBytes = UploadedBytes,
            DownloadedBytes = DownloadedBytes
        };
    }

    #endregion

    #region Properties

    /// <summary><c>sample_seed</c>: the seed of the run's samples (<see cref="Settlement.ProofSample"/>), 64 hexadecimal digits.</summary>
    [ToString]
    public string SampleSeed { get; set; } = "";

    /// <summary><c>bytes_moved.packages</c>: the packages, each as often as a machine answered it.</summary>
    [ToString]
    public long PackageBytes { get; set; }

    /// <summary><c>bytes_moved.results</c>: the rows the machines returned.</summary>
    [ToString]
    public long ResultBytes { get; set; }

    /// <summary><c>bytes_moved.exports_uploaded</c>: the exports the machines that checked stored with the server.</summary>
    [ToString]
    public long UploadedBytes { get; set; }

    /// <summary><c>bytes_moved.exports_downloaded</c>: the exports the machines that confirmed were given.</summary>
    [ToString]
    public long DownloadedBytes { get; set; }

    #endregion
}
