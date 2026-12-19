using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// A package at work on a node: its reference and its entries, held to each other; the profile it runs
/// on; how many processes the machine holds for it; its folder; who hears how it goes.
/// </summary>
/// <typeparam name="TEntry">What an entry is.</typeparam>
internal sealed class ProofPackageRun<TEntry> where TEntry : class
{
    #region Properties

    /// <summary>The package's reference.</summary>
    public required ProofBatchData Package { get; init; }

    /// <summary>The run's options, which the reference carries, with the defaults in place of what was not set.</summary>
    public required ProofCheckOptionsData Options { get; init; }

    /// <summary>The package's entries, in its blob's order.</summary>
    public required IReadOnlyList<TEntry> Entries { get; init; }

    /// <summary>The Lean the entries run with, and whether the package may begin another import (<see cref="ProofLeanSetup.ForPackage"/>).</summary>
    public required ProofLeanSetup Setup { get; init; }

    /// <summary>How many processes the machine holds at once now; at least 1.</summary>
    public required int Degree { get; init; }

    /// <summary>The package's own folder, removed when it is over.</summary>
    public required string Folder { get; init; }

    /// <summary>The share's picture.</summary>
    public required ProofNodeProgress Progress { get; init; }

    /// <summary>What the processes cost.</summary>
    public ProofPackageTally Tally { get; } = new();

    #endregion
}
