using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// What the Proof controller of the process that answers carries and can do
/// (<c>proof.diagnostics@1</c>): its version, the platform as a runtime identifier, the toolchains and
/// profiles it holds, its disk and memory, on Windows the commit limit and charge, the sandbox and why
/// there is none, and how many Lean processes a <c>check</c> runs at once, with why. Nothing here names
/// the machine: numbers, versions, ids and fixed words without a path.
/// <para>
/// Published into the platform's job document vocabulary as <c>proof.diagnostics@1</c>: an application
/// that is not .NET reads the diagnostics as a document of this type.
/// </para>
/// </summary>
[JobDocumentContract("proof.diagnostics@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofRuntimeDiagnosticsData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofRuntimeDiagnosticsData other)
            return false;

        return ControllerVersion.Is(other.ControllerVersion)
               && Platform.Is(other.Platform)
               && ToolchainsHeld.Is(other.ToolchainsHeld)
               && ProfilesHeld.Is(other.ProfilesHeld)
               && FreeDiskBytes.Is(other.FreeDiskBytes)
               && MemoryBytes.Is(other.MemoryBytes)
               && AvailableMemoryBytes.Is(other.AvailableMemoryBytes)
               && CommitLimitBytes.Is(other.CommitLimitBytes)
               && CommitChargedBytes.Is(other.CommitChargedBytes)
               && Sandbox.Is(other.Sandbox)
               && SandboxProblem.Is(other.SandboxProblem)
               && CheckDegree.Is(other.CheckDegree)
               && DegreeReason.Is(other.DegreeReason);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofRuntimeDiagnosticsData Clone()
    {
        return new ProofRuntimeDiagnosticsData
        {
            ControllerVersion = ControllerVersion,
            Platform = Platform,
            ToolchainsHeld = [.. ToolchainsHeld],
            ProfilesHeld = [.. ProfilesHeld],
            FreeDiskBytes = FreeDiskBytes,
            MemoryBytes = MemoryBytes,
            AvailableMemoryBytes = AvailableMemoryBytes,
            CommitLimitBytes = CommitLimitBytes,
            CommitChargedBytes = CommitChargedBytes,
            Sandbox = Sandbox,
            SandboxProblem = SandboxProblem,
            CheckDegree = CheckDegree,
            DegreeReason = DegreeReason
        };
    }

    #endregion

    #region Properties

    /// <summary>The controller's version.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string ControllerVersion { get; set; } = "";

    /// <summary>A runtime identifier (<c>linux-x64</c>, <c>win-x64</c>, <c>osx-arm64</c>).</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Platform { get; set; } = "";

    /// <summary>The Lean versions whose toolchain the process holds.</summary>
    [MemoryPackOrder(2)]
    public List<string> ToolchainsHeld { get; set; } = [];

    /// <summary>The ids of the profiles the process holds.</summary>
    [MemoryPackOrder(3)]
    public List<string> ProfilesHeld { get; set; } = [];

    /// <summary>The free disk of the client's folders, in bytes.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public long FreeDiskBytes { get; set; }

    /// <summary>The machine's memory, in bytes.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public long MemoryBytes { get; set; }

    /// <summary>The memory available now, in bytes.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public long AvailableMemoryBytes { get; set; }

    /// <summary>The commit limit (Windows); 0 elsewhere.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public long CommitLimitBytes { get; set; }

    /// <summary>The commit charged now (Windows); 0 elsewhere.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public long CommitChargedBytes { get; set; }

    /// <summary><c>bwrap</c> or <c>none</c>.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public string Sandbox { get; set; } = "";

    /// <summary>Why there is no sandbox, in fixed words without a path; empty when there is one or none is needed.</summary>
    [ToString]
    [MemoryPackOrder(10)]
    public string SandboxProblem { get; set; } = "";

    /// <summary>The Lean processes a <c>check</c> runs at once here.</summary>
    [ToString]
    [MemoryPackOrder(11)]
    public int CheckDegree { get; set; }

    /// <summary>Why: <c>cores</c>, <c>cap</c>, <c>memory</c>, <c>commit</c> or <c>no_memory</c>.</summary>
    [ToString]
    [MemoryPackOrder(12)]
    public string DegreeReason { get; set; } = "";

    #endregion
}
