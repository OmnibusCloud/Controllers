namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>One copy of a package of a <c>replay</c> a node was given, before it answers.</summary>
/// <param name="Node">The node's place in the pool.</param>
/// <param name="FanOut">Which call for nodes of the job it came with, from 1: a fan-out, or a host's count of its machines.</param>
/// <param name="Package">The package as it reached the node: what travels of it, read back.</param>
internal sealed record ProofTestReplayCopy(int Node, int FanOut, object Package);
