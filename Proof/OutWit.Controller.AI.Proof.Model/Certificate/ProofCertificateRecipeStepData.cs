using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// One step of a reader's recipe: the program and its version, its arguments as a list (never one shell
/// line), the digests of the inputs it reads, and its resource settings apart from its mathematical
/// parameters. What a step needs beside its arguments has members of its own, never a shell's syntax
/// inside an argument: the platforms it is for, the folder it runs in, the variables it sets, the file
/// its standard output is written to, the files it holds to their digests, and the verification of the
/// certificate whose ending it repeats.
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
               && WallSeconds.Is(other.WallSeconds)
               && Platforms.Is(other.Platforms)
               && Folder.Is(other.Folder)
               && Environment.Is(other.Environment)
               && Output.Is(other.Output)
               && Checks.Is(other.Checks)
               && Verification.Is(other.Verification);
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
            WallSeconds = WallSeconds,
            Platforms = Platforms is null ? null : [.. Platforms],
            Folder = Folder,
            Environment = Environment?.Select(variable => variable.Clone()).ToList(),
            Output = Output,
            Checks = Checks?.Select(check => check.Clone()).ToList(),
            Verification = Verification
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

    /// <summary>
    /// <c>platforms</c>: the platforms the step is for (<c>linux-x64</c>, <c>osx-arm64</c>, <c>win-x64</c>), where one
    /// needs another archive or another flag; null or empty: every platform.
    /// </summary>
    [MemoryPackOrder(7)]
    public List<string>? Platforms { get; set; }

    /// <summary><c>folder</c>: the folder the step runs in, relative to the reader's folder; null: the reader's folder.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public string? Folder { get; set; }

    /// <summary><c>environment</c>: the variables the step sets for its program alone; null: none.</summary>
    [MemoryPackOrder(9)]
    public List<ProofCertificateVariableData>? Environment { get; set; }

    /// <summary><c>output</c>: the file the program's standard output is written to, relative to the step's folder; null: none.</summary>
    [ToString]
    [MemoryPackOrder(10)]
    public string? Output { get; set; }

    /// <summary><c>checks</c>: the files the step holds to their SHA-256, given to its program on its standard input; null: none.</summary>
    [MemoryPackOrder(11)]
    public List<ProofCertificateCheckData>? Checks { get; set; }

    /// <summary>
    /// <c>verification</c>: <c>compare</c> or <c>kernel</c> when the step repeats that verification of the certificate,
    /// whose ending its own is held to; null otherwise.
    /// </summary>
    [ToString]
    [MemoryPackOrder(12)]
    public string? Verification { get; set; }

    #endregion
}
