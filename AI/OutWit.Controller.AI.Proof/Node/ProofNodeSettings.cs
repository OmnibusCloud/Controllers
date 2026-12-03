using System.Collections.Concurrent;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Profile;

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

    /// <summary>The admission; null: the process's own, over the machine's figures.</summary>
    public ProofDegreeAdmission? Admission { get; init; }

    /// <summary>What the profile is made of; null: the pins.</summary>
    public ProofProfileSet? Set { get; init; }

    /// <summary>The toolchain's programs that make a profile; null: the toolchain's own.</summary>
    public IProofProfileTools? Tools { get; init; }

    /// <summary>What runs on a package's entries; null: the toolchain's own programs.</summary>
    public IProofNodeLean? Lean { get; init; }

    /// <summary>The nodes made with these settings, by their folders.</summary>
    internal ConcurrentDictionary<string, ProofNode> Nodes { get; } = new(StringComparer.Ordinal);

    #endregion
}
