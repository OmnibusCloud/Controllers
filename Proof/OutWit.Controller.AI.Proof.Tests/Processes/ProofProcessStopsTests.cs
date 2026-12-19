using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// The order in which stops decide when several are seen: the cancel, then the memory cap, then the
/// wall cap, then a signal, then the exit; and a meter's record of the platform's cap decides as the
/// runner's own does, on a program that ended by itself too.
/// </summary>
[TestFixture]
public sealed class ProofProcessStopsTests
{
    #region Precedence Tests

    [TestCase(true, true, true, nameof(ProofProcessEnding.Cancelled))]
    [TestCase(true, false, true, nameof(ProofProcessEnding.Cancelled))]
    [TestCase(false, true, true, nameof(ProofProcessEnding.MemoryCapped))]
    [TestCase(false, true, false, nameof(ProofProcessEnding.MemoryCapped))]
    [TestCase(false, false, true, nameof(ProofProcessEnding.TimedOut))]
    public void TheFirstStopOfTheOrderDecidesTest(bool cancelled, bool memory, bool wall, string ending)
    {
        Assert.That(ProofProcessStops.First(cancelled, memory, wall), Is.EqualTo(Enum.Parse<ProofProcessEnding>(ending)));
    }

    [Test]
    public void NoStopIsNoneTest()
    {
        Assert.That(ProofProcessStops.First(false, false, false), Is.Null);
    }

    [Test]
    public void OurStopDecidesBeforeASignalAndASignalBeforeTheExitTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofProcessStops.Of(ProofProcessEnding.TimedOut, 9), Is.EqualTo(ProofProcessEnding.TimedOut));
            Assert.That(ProofProcessStops.Of(null, 9), Is.EqualTo(ProofProcessEnding.Signaled));
            Assert.That(ProofProcessStops.Of(null, null), Is.EqualTo(ProofProcessEnding.Exited));
        });
    }

    #endregion

    #region Meter Tests

    [Test]
    public void AMetersRecordOfTheCapDecidesOnAProgramThatEndedByItselfTest()
    {
        using var folder = new Profile.ProofProfileFolder();
        var meter = new ProofMeterFake { ActsAfterEnd = true };
        var request = Mock.ProofProcessPrograms.Shell("exit /b 0", "exit 0", TimeSpan.FromSeconds(60), folder.Path);
        var result = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = request.Program, Arguments = request.Arguments, Folder = request.Folder, Environment = request.Environment, WallCap = request.WallCap, Meter = meter
        }, new Mock.ProofProcessLinesSink());

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.MemoryCapped));
            Assert.That(result.ExitCode, Is.EqualTo(0), "the program's own exit is kept beside our record");
            Assert.That(meter.SawTheEnd, Is.True);
            Assert.That(meter.Swept, Is.True);
        });
    }

    [Test]
    public void AMeterThatAsksTheTreeToEndEndsItAsItsMemoryCapTest()
    {
        using var folder = new Profile.ProofProfileFolder();
        var meter = new ProofMeterFake { ActsAtSample = 3 };
        var request = Mock.ProofProcessPrograms.Hold(16, 60, TimeSpan.FromSeconds(120));
        var result = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = request.Program, Arguments = request.Arguments, Folder = folder.Path, Environment = request.Environment, WallCap = request.WallCap, Meter = meter,
            SampleEvery = TimeSpan.FromMilliseconds(50)
        }, new Mock.ProofProcessLinesSink());

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.MemoryCapped));
            Assert.That(result.Seconds, Is.LessThan(30), "the tree was ended at once, not at its wall cap");
            Assert.That(result.PeakMemory, Is.GreaterThanOrEqualTo(meter.Peak), "the meter's peak counts in the run's");
            Assert.That(meter.Samples, Is.GreaterThanOrEqualTo(3));
        });
    }

    #endregion

    #region Fakes

    /// <summary>A meter that says the platform's cap acted at a sample, or once the program ended.</summary>
    private sealed class ProofMeterFake : IProofProcessMeter
    {
        public long Sample(ProofProcessTree tree)
        {
            Samples++;
            if (ActsAtSample > 0 && Samples >= ActsAtSample)
                CapActed = true;

            return 12345;
        }

        public void Ended(ProofProcessTree tree)
        {
            SawTheEnd = true;
            if (ActsAfterEnd)
                CapActed = true;
        }

        public void Sweep()
        {
            Swept = true;
        }

        public int ActsAtSample { get; init; }

        public bool ActsAfterEnd { get; init; }

        public int Samples { get; private set; }

        public bool SawTheEnd { get; private set; }

        public bool Swept { get; private set; }

        public bool CapActed { get; private set; }

        public long Peak => 54321;
    }

    #endregion
}
