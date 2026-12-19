using System.Collections.Concurrent;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// What stands in for the machine and the controller's own pins on a node of a test: its figures, the
/// profile, the toolchain's programs. A node of a client has none.
/// </summary>
internal sealed class ProofNodeSettings
{
    #region Properties

    /// <summary>Reads the machine's figures; null: the system's.</summary>
    public Func<ProofDegreeMachine>? Machine { get; init; }

    /// <summary>The admission; null: one over <see cref="Machine"/> when that is given, the process's own otherwise.</summary>
    public ProofDegreeAdmission? Admission { get; init; }

    /// <summary>The free bytes of a folder's disk; null: the system's word.</summary>
    public Func<string, long>? Free { get; init; }

    /// <summary>How the profile's archives are fetched; null: as a node does.</summary>
    public ProofProfileFetchPolicy? Fetch { get; init; }

    /// <summary>The waits between the attempts of a blob's transfer; null: a node's, four minutes in all.</summary>
    public IReadOnlyList<TimeSpan>? Retries { get; init; }

    /// <summary>What the profile is made of; null: the pins.</summary>
    public ProofProfileSet? Set { get; init; }

    /// <summary>The toolchain's programs that make a profile; null: the toolchain's own.</summary>
    public IProofProfileTools? Tools { get; init; }

    /// <summary>What runs on a package's entries; null: the toolchain's own programs.</summary>
    public IProofNodeLean? Lean { get; init; }

    /// <summary>What the machine puts around a verification's tree; null: what its probes find.</summary>
    public Func<ProofReplayMeans>? Means { get; init; }

    /// <summary>The program in the second kernel's place, and its first arguments; null: the toolchain's nanoda.</summary>
    public IReadOnlyList<string>? KernelProgram { get; init; }

    /// <summary>The program in lake's place for a verification's comparator, and its first arguments; null: the toolchain's lake.</summary>
    public IReadOnlyList<string>? ComparatorProgram { get; init; }

    /// <summary>Finds the git and the curl a profile is made with, given a folder of the caller's own; null: what the machine has.</summary>
    public Func<string, CancellationToken, ProofProfilePrograms>? Programs { get; init; }

    /// <summary>Where a Lean release is described when a profile is made; null: GitHub's API.</summary>
    public string? Releases { get; init; }

    /// <summary>The nodes made with these settings, by their folders.</summary>
    internal ConcurrentDictionary<string, ProofNode> Nodes { get; } = new(StringComparer.Ordinal);

    #endregion
}
