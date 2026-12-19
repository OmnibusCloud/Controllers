using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Live.Server;

namespace OutWit.Controller.AI.Proof.Live.Commands;

/// <summary>What a command that talks to a server works with: the server, where its lines go, and the rule of what no line and no document may name.</summary>
/// <param name="Server">The server.</param>
/// <param name="Output">Where the lines go: held line by line to the rule when it is the tool's guard.</param>
/// <param name="Leaks">The rule; the ids of the jobs and the blobs the command makes are allowed in it as they come.</param>
internal sealed record ProofLiveSession(IProofLiveServer Server, TextWriter Output, ProofLiveLeaks Leaks);
