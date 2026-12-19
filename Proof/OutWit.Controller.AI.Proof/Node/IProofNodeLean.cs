using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// What a node runs of the toolchain on a package's entries. Each call blocks until its programs have
/// ended, takes their shares of the machine itself, and answers a cancel with a result that says so (the
/// pair of exports: by throwing) once nothing of it runs any more.
/// </summary>
internal interface IProofNodeLean
{
    #region Functions

    /// <summary>Runs items through pooled processes.</summary>
    /// <param name="setup">The profile.</param>
    /// <param name="items">The items.</param>
    /// <param name="options">The pool's options; the admission is the node's whatever they say.</param>
    /// <param name="token">Cancels the run.</param>
    /// <returns>A row for every item.</returns>
    ProofPoolRun Pool(ProofLeanSetup setup, IReadOnlyList<ProofLeanItem> items, ProofPoolOptions options, CancellationToken token);

    /// <summary>Runs one item in a fresh process that writes its compiled module, once more when the machine ended it.</summary>
    /// <param name="setup">The profile.</param>
    /// <param name="item">The item.</param>
    /// <param name="token">Cancels the run.</param>
    /// <returns>What it came to.</returns>
    ProofCheckResult Check(ProofLeanSetup setup, ProofLeanItem item, CancellationToken token);

    /// <summary>Exports an item whose own run accepted it and wrote its module.</summary>
    /// <param name="setup">The profile.</param>
    /// <param name="item">The item.</param>
    /// <param name="result">Its run.</param>
    /// <param name="token">Cancels the export.</param>
    /// <returns>The export, or why there is none.</returns>
    ProofLeanExportResult Written(ProofLeanSetup setup, ProofLeanItem item, ProofCheckResult result, CancellationToken token);

    /// <summary>Runs an item a pooled process accepted again, in a fresh process that writes its module, and exports it.</summary>
    /// <param name="setup">The profile.</param>
    /// <param name="item">The item.</param>
    /// <param name="token">Cancels the run and the export.</param>
    /// <returns>The export, or why there is none.</returns>
    ProofLeanExportResult Again(ProofLeanSetup setup, ProofLeanItem item, CancellationToken token);

    /// <summary>Elaborates a challenge alone and exports it.</summary>
    /// <param name="setup">The profile.</param>
    /// <param name="request">The challenge.</param>
    /// <param name="token">Cancels both.</param>
    /// <returns>Whether it elaborated, and its export.</returns>
    ProofChallengeResult Challenge(ProofLeanSetup setup, ProofChallengeRequest request, CancellationToken token);

    /// <summary>Elaborates a <c>replay</c> challenge's modules on the revision's profile and exports the last (<see cref="ProofChallengeReplay"/>).</summary>
    /// <param name="revision">The revision's toolchain and library.</param>
    /// <param name="request">The challenge and its bounds.</param>
    /// <param name="token">Ends every program.</param>
    /// <returns>What it came to.</returns>
    ProofChallengeReplayResult ReplayChallenge(ProofLeanSetup revision, ProofChallengeReplayRequest request, CancellationToken token);

    /// <summary>Confirms an export against its challenge's.</summary>
    /// <param name="setup">The toolchain and the comparator's helper.</param>
    /// <param name="request">The two exports.</param>
    /// <param name="token">Cancels the confirmation.</param>
    /// <returns>What the comparator came to.</returns>
    ProofConfirmResult Confirm(ProofLeanSetup setup, ProofConfirmRequest request, CancellationToken token);

    /// <summary>Makes the pair of exports the benchmark confirms.</summary>
    /// <param name="setup">The toolchain.</param>
    /// <param name="folder">The folder it is made in.</param>
    /// <param name="token">Cancels it.</param>
    /// <returns>The pair, or why there is none.</returns>
    /// <exception cref="OperationCanceledException">It was cancelled.</exception>
    ProofBenchmarkPair Pair(ProofLeanSetup setup, string folder, CancellationToken token);

    #endregion
}
