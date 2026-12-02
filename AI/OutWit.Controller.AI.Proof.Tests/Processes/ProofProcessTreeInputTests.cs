using System.Diagnostics;
using System.Text;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Mock;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofProcessPrograms;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// What a long-lived program needs of its process tree, with the platform's own programs: a
/// standard input the caller writes when the request asks for one, and none otherwise; the
/// program's number; and the memory the program alone holds, read while it runs.
/// </summary>
[TestFixture]
public sealed class ProofProcessTreeInputTests
{
    #region Constants

    private static readonly TimeSpan CAP = TimeSpan.FromSeconds(60);

    #endregion

    #region Input Tests

    [Test]
    public void TheProgramReadsWhatTheCallerWritesTest()
    {
        using var tree = ProofProcessTree.Start(Copy(input: true));
        var sink = new ProofProcessLinesSink();
        var reading = Task.Run(() => new ProofProcessLines(sink, 1024, 1 << 20).Pump(tree.Output));

        tree.Input!.Write(Encoding.UTF8.GetBytes("written to the pool\n"));
        tree.Input.Flush();
        tree.Input.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(reading.Wait(CAP), Is.True, "the program ends at the end of its input");
            Assert.That(sink.Lines, Is.EqualTo(new[] { "written to the pool" }));
        });
    }

    [Test]
    public void AProgramAskedForNoInputReadsNothingTest()
    {
        using var tree = ProofProcessTree.Start(Copy(input: false));
        var sink = new ProofProcessLinesSink();
        var reading = Task.Run(() => new ProofProcessLines(sink, 1024, 1 << 20).Pump(tree.Output));

        Assert.Multiple(() =>
        {
            Assert.That(tree.Input, Is.Null);
            Assert.That(reading.Wait(CAP), Is.True, "the program finds its input at an end at once");
            Assert.That(sink.Lines, Is.Empty);
        });
    }

    #endregion

    #region Memory Tests

    [Test]
    public void TheMemoryTheProgramAloneHoldsIsReadTest()
    {
        using var tree = ProofProcessTree.Start(Hold(200, 60, CAP));
        var watch = Stopwatch.StartNew();
        long held = 0;
        while (watch.Elapsed < CAP && held < 150L << 20)
        {
            held = tree.SamplePrivate();
            Thread.Sleep(100);
        }

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.GreaterThan(150L << 20));
            Assert.That(Running(tree.Id), Is.True, "the number is the program's");
        });

        tree.Kill();
        for (var attempt = 0; attempt < 500 && !tree.HasExited(); attempt++)
            Thread.Sleep(10);

        Assert.That(tree.SamplePrivate(), Is.Zero, "an ended program holds nothing");
    }

    #endregion

    #region Tools

    /// <summary>A program that writes what it reads: <c>sort</c> on Windows, <c>cat</c> elsewhere.</summary>
    private static ProofProcessRequest Copy(bool input)
    {
        return new ProofProcessRequest
        {
            Program = OperatingSystem.IsWindows() ? Path.Combine(Environment.SystemDirectory, "sort.exe") : "/bin/cat",
            Folder = Path.GetTempPath(),
            Environment = Base(),
            WallCap = CAP,
            Input = input
        };
    }

    private static bool Running(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    #endregion
}
