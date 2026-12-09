using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>The full stage's steps of one state: the caps, the pre-check, compare and kernel.</summary>
internal sealed record ProofCertificateFullPart(ProofStepData? Caps, ProofStepData? Precheck, ProofStepData? Compare, ProofStepData? Kernel);
