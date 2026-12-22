using OutWit.Controller.AI.Proof.Processes;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofProcessPrograms;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// The measure of a verification's tree on macOS: memory a program has given back does not count against its cap
/// although it stays resident, memory it holds does, and the run's peak is of the same measure as the cap.
/// </summary>
[TestFixture]
[Platform(Include = "MacOsX")]
public sealed class ProofProcessMeterFootprintTests
{
    #region Constants

    private const long MEBIBYTE = 1L << 20;

    private static readonly TimeSpan CAP = TimeSpan.FromSeconds(60);

    #endregion

    #region Functions

    [Test]
    public void MemoryThatWasGivenBackDoesNotCountTest()
    {
        // 400 MiB held twice, one after the other: 800 MiB stay resident where the machine has memory free, and never more than one half is held.
        var resident = 0L;
        var request = TestProgram([ProofTestProgram.GIVE_BACK, "400", "3"], CAP);
        var result = Run(request, 650 * MEBIBYTE, tree => resident = Math.Max(resident, tree.SampleMemory()));

        TestContext.Out.WriteLine($"resident at the most {resident / MEBIBYTE} MiB");
        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(result.ExitCode, Is.Zero, "the system took the memory back");
            Assert.That(result.PeakMemory, Is.InRange(400 * MEBIBYTE, 650 * MEBIBYTE), "the peak is the footprint's, not the resident memory's");
        });
    }

    [Test]
    public void MemoryThatIsHeldEndsTheTreeAtItsCapTest()
    {
        var result = Run(Hold(1024, 600, CAP), 256 * MEBIBYTE);

        Assert.Multiple(() =>
        {
            Assert.That(result.Ending, Is.EqualTo(ProofProcessEnding.MemoryCapped));
            Assert.That(result.PeakMemory, Is.GreaterThan(256 * MEBIBYTE));
        });
    }

    [Test]
    public void TheWholeGroupIsMeasuredTest()
    {
        // The shell holds nothing: what counts is its child's.
        var child = Hold(300, 3, CAP);
        var line = $"'{child.Program}' {string.Join(' ', child.Arguments.Select(argument => "'" + argument.Replace("'", "'\\''", StringComparison.Ordinal) + "'"))}; exit 7";
        var result = Run(Shell("", line, CAP), 0);

        Assert.Multiple(() =>
        {
            Assert.That(result.ExitCode, Is.EqualTo(7));
            Assert.That(result.PeakMemory, Is.GreaterThan(250 * MEBIBYTE));
        });
    }

    #endregion

    #region Tools

    private static ProofProcessResult Run(ProofProcessRequest request, long memoryCap, Action<ProofProcessTree>? sampled = null)
    {
        if (!OperatingSystem.IsMacOS())
            throw new PlatformNotSupportedException();

        var result = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = request.Program, Arguments = request.Arguments, Folder = request.Folder, Environment = request.Environment, WallCap = request.WallCap, MemoryCap = memoryCap,
            Meter = new ProofMeterBeside(new ProofProcessMeterFootprint(), sampled)
        }, new Mock.ProofProcessLinesSink());
        TestContext.Out.WriteLine($"{result.Ending}, exit {result.ExitCode}, {result.Seconds:F2} s, peak {result.PeakMemory / MEBIBYTE} MiB {result.StartError}");
        return result;
    }

    #endregion

    #region Fakes

    /// <summary>The meter, with a look at the tree beside each of its samples.</summary>
    private sealed class ProofMeterBeside(IProofProcessMeter meter, Action<ProofProcessTree>? sampled) : IProofProcessMeter
    {
        public long Sample(ProofProcessTree tree)
        {
            sampled?.Invoke(tree);
            return meter.Sample(tree);
        }

        public void Ended(ProofProcessTree tree)
        {
            meter.Ended(tree);
        }

        public void Sweep()
        {
            meter.Sweep();
        }

        public bool CapActed => meter.CapActed;

        public long Peak => meter.Peak;

        public bool IsOwnMeasure => meter.IsOwnMeasure;
    }

    #endregion
}
