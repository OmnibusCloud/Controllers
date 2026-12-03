using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>One package a node worked on, before its result goes back.</summary>
/// <param name="Node">The node's place in the pool.</param>
/// <param name="FanOut">Which fan-out of the job it is, from 1.</param>
/// <param name="Package">The package as the node was given it.</param>
/// <param name="Result">What the work gave.</param>
internal sealed record ProofTestNodeWork(int Node, int FanOut, ProofBatchData Package, ProofResultBatchData Result);
