using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// One step of a reader's recipe: the program and its version, its arguments as a list (never one shell
/// line), the digests of the inputs it reads, and its resource settings apart from its mathematical
/// parameters.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateRecipeStepData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateRecipeStepData other)
            return false;

        return Program.Is(other.Program)
               && Version.Is(other.Version)
               && Arguments.Is(other.Arguments)
               && Inputs.Is(other.Inputs)
               && Threads.Is(other.Threads)
               && MemoryBytes.Is(other.MemoryBytes)
               && WallSeconds.Is(other.WallSeconds);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateRecipeStepData Clone()
    {
        return new ProofCertificateRecipeStepData
        {
            Program = Program,
            Version = Version,
            Arguments = [.. Arguments],
            Inputs = [.. Inputs],
            Threads = Threads,
            MemoryBytes = MemoryBytes,
            WallSeconds = WallSeconds
        };
    }

    #endregion

    #region Properties

    /// <summary><c>program</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Program { get; set; } = "";

    /// <summary><c>version</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Version { get; set; } = "";

    /// <summary><c>arguments</c>: one argument an entry.</summary>
    [MemoryPackOrder(2)]
    public List<string> Arguments { get; set; } = [];

    /// <summary>The SHA-256 of each input the step reads.</summary>
    [MemoryPackOrder(3)]
    public List<string> Inputs { get; set; } = [];

    /// <summary>The threads.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int Threads { get; set; }

    /// <summary>The memory, in bytes.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public long MemoryBytes { get; set; }

    /// <summary>The wall time, in seconds.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public long WallSeconds { get; set; }

    #endregion
}
