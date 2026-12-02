using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// A kernel the controller runs, as the provenance and the capabilities name it: its name, its version,
/// the program that runs it, the verification it runs in, and the threads it is given.
/// </summary>
public sealed class ProofKernelData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofKernelData other)
            return false;

        return Name.Is(other.Name)
               && Version.Is(other.Version)
               && Program.Is(other.Program)
               && Verification.Is(other.Verification)
               && Threads.Is(other.Threads);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofKernelData Clone()
    {
        return new ProofKernelData
        {
            Name = Name,
            Version = Version,
            Program = Program,
            Verification = Verification,
            Threads = Threads
        };
    }

    #endregion

    #region Properties

    /// <summary><c>name</c>: <c>lean</c> or <c>nanoda</c>.</summary>
    [ToString]
    public string Name { get; set; } = "";

    /// <summary><c>version</c>.</summary>
    [ToString]
    public string Version { get; set; } = "";

    /// <summary><c>program</c>: the program that runs it (<c>lake comparator</c>, <c>nanoda_bin</c>).</summary>
    [ToString]
    public string Program { get; set; } = "";

    /// <summary><c>verification</c>: the verification it runs in (<c>compare</c>, <c>kernel</c>).</summary>
    [ToString]
    public string Verification { get; set; } = "";

    /// <summary><c>threads</c>: the threads it is given.</summary>
    [ToString]
    public int Threads { get; set; }

    #endregion
}
