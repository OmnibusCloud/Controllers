using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Replay;

/// <summary>
/// The units a fan-out of the full stage is dealt by, beside what the verifications took on one machine: the seconds
/// recorded of the kits and of the shorter RH/GRH formalization, each comparator's against nanoda's on the same exports.
/// </summary>
[TestFixture]
public sealed class ProofVerificationUnitsTests
{
    #region Tests

    // The exports' megabytes, solution and challenge: the units of compare and of kernel.
    [TestCase(470, 80, 22.0, 4.7)]
    [TestCase(5_170, 360, 221.2, 51.7)]
    [TestCase(1, 1, 1.0, 1.0)]
    public void AVerificationCostsWhatItsProgramReadsTest(long solution, long challenge, double compare, double kernel)
    {
        var package = new ProofVerificationPackageData { ExportBytes = solution * 1_000_000, ChallengeExportBytes = challenge * 1_000_000 };

        Assert.Multiple(() =>
        {
            Assert.That(ProofVerificationUnits.Of(ProofResultWords.COMPARE, package), Is.EqualTo(compare).Within(1e-9));
            Assert.That(ProofVerificationUnits.Of(ProofResultWords.KERNEL, package), Is.EqualTo(kernel).Within(1e-9));
        });
    }

    #endregion
}
