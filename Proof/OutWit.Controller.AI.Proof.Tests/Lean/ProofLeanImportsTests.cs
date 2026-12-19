using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean;

/// <summary>
/// Whether a package may begin another import: until one has passed its cap, the admission's own answer; after it no
/// share, at once and also for a request that waited; what runs keeps its share; another package is asked for itself;
/// and a process that was not started reads as a profile that did not load, which is not tried again.
/// </summary>
[TestFixture]
public sealed class ProofLeanImportsTests
{
    #region Constants

    private static readonly TimeSpan WAIT = TimeSpan.FromSeconds(10);

    #endregion

    #region Tests

    [Test]
    public void NoImportBeginsOnceOneHasPassedItsCapTest()
    {
        var admission = ProofDegreeFake.Roomy();
        var setup = new ProofLeanSetup { Root = "" };
        var (package, other) = (setup.ForPackage(), setup.ForPackage());
        using var running = package.EnterImport(admission, CancellationToken.None);

        package.Imports!.GiveUp();

        using var refused = package.EnterImport(admission, CancellationToken.None);
        using var ofOther = other.EnterImport(admission, CancellationToken.None);
        using var ofNone = setup.EnterImport(admission, CancellationToken.None);
        using var ofSearching = package.Searching("more").EnterImport(admission, CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(running.IsAdmitted, Is.True);
            Assert.That(refused.Outcome, Is.EqualTo(ProofDegreeShareOutcome.GivenUp));
            Assert.That(ofOther.IsAdmitted, Is.True, "the state is the package's");
            Assert.That(ofNone.IsAdmitted, Is.True);
            Assert.That(ofSearching.Outcome, Is.EqualTo(ProofDegreeShareOutcome.GivenUp), "a setup made of the package's is the package's");
            Assert.That(admission.Held, Is.EqualTo(3), "what runs keeps its share, and the refused took none");
        });
    }

    [Test]
    public void ARequestThatWaitsIsToldAtOnceTest()
    {
        // The machine holds one process, and is read again once a minute.
        var admission = new ProofDegreeFake(ProofDegreeFake.Linux(cores: 4, total: 15.6, available: 9.0)).Admission(TimeSpan.FromMinutes(1));
        var package = new ProofLeanSetup { Root = "" }.ForPackage();
        using var running = package.EnterImport(admission, CancellationToken.None);
        using var end = new CancellationTokenSource();
        var waiting = Task.Run(() => package.EnterImport(admission, end.Token));
        Assert.That(waiting.Wait(TimeSpan.FromMilliseconds(300)), Is.False);

        package.Imports!.GiveUp();
        var told = waiting.Wait(WAIT);

        // A request nobody told ends with the test.
        end.Cancel();
        Assert.Multiple(() =>
        {
            Assert.That(told, Is.True);
            Assert.That(waiting.Result.Outcome, Is.EqualTo(ProofDegreeShareOutcome.GivenUp));
            Assert.That(admission.Held, Is.EqualTo(1));
        });
    }

    [Test]
    public void ACancelIsACancelTest()
    {
        var admission = ProofDegreeFake.Roomy();
        var package = new ProofLeanSetup { Root = "" }.ForPackage();
        package.Imports!.GiveUp();
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();

        Assert.That(package.EnterImport(admission, cancel.Token).Outcome, Is.EqualTo(ProofDegreeShareOutcome.Cancelled));
    }

    [Test]
    public void AProcessThatWasNotStartedIsAProfileThatDidNotLoadTest()
    {
        var result = ProofLeanRun.NotAdmitted(ProofDegreeShare.GivenUp(ProofLeanImports.GIVEN_UP));

        Assert.Multiple(() =>
        {
            Assert.That((result.Verdict, result.Cause, result.Seconds), Is.EqualTo((ProofCheckVerdict.Undetermined, ProofCheckCause.ProfileNotLoaded, 0.0)));
            Assert.That(ProofLeanRetry.IsEndedByMachine(result), Is.False, "and the same machine is not asked again");
        });
    }

    #endregion
}
