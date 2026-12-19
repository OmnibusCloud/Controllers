namespace OutWit.Controller.AI.Proof.Tests.Certify.Real;

/// <summary>A project's revision, as its manifest declares it.</summary>
/// <param name="Lean">The Lean version.</param>
/// <param name="LeanGithash">The Lean build's commit.</param>
/// <param name="Mathlib">The Mathlib commit.</param>
internal sealed record ProofCertifyRevision(string Lean, string LeanGithash, string Mathlib);
