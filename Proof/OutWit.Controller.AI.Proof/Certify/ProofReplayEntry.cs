namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>A package of a step's first round, the verification it is read as, and how it settled.</summary>
/// <param name="Record">The package of the first round.</param>
/// <param name="Ruling">How it settled.</param>
/// <param name="Verification">The verification it is read as.</param>
internal sealed record ProofReplayEntry(ProofReplayPackageRecordData Record, ProofReplayRuling Ruling, string Verification);
