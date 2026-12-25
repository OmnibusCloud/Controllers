using System.Diagnostics;
using OutWit.Controller.Render.Tests.Mock;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// The process a render runs in, with a program of the system in Blender's place: its output and exit code, the end of
/// one that stopped working, and that one which is silent but computes is waited for.
/// </summary>
[TestFixture]
public sealed class BlenderProcessTests
{
    #region Constants

    private static readonly TimeSpan PATIENCE = TimeSpan.FromSeconds(40);

    #endregion

    #region Output Tests

    [Test]
    public async Task TheOutputAndTheExitCodeComeBackTest()
    {
        var (exitCode, stdout, stderr) = await Shell().RunAsync(Script("echo out& echo err 1>&2& exit 3", "echo out; echo err 1>&2; exit 3"), CancellationToken.None).WaitAsync(PATIENCE);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(3));
            Assert.That(stdout.Trim(), Is.EqualTo("out"));
            Assert.That(stderr.Trim(), Is.EqualTo("err"));
        });
    }

    [Test]
    public async Task EveryLineIsHandedOnAsItComesTest()
    {
        var lines = new List<string>();

        var (_, stdout, _) = await Shell().RunAsync(Script("echo one& echo two", "echo one; echo two"), CancellationToken.None, onStdoutLine: line => lines.Add(line.Trim())).WaitAsync(PATIENCE);

        Assert.Multiple(() =>
        {
            Assert.That(lines, Is.EqualTo(new[] { "one", "two" }));
            Assert.That(stdout, Does.Contain("one").And.Contain("two"));
        });
    }

    #endregion

    #region Stall Tests

    [Test]
    public async Task AProcessThatStopsWorkingIsEndedTest()
    {
        var watch = new BlenderStallWatch(TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(250));
        var started = Stopwatch.StartNew();

        var (exitCode, stdout, stderr) = await Shell().RunAsync(Script("echo before& ping -n 120 127.0.0.1 >nul", "echo before; sleep 120"), CancellationToken.None, stallWatch: watch).WaitAsync(PATIENCE);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(BlenderProcess.STALLED_EXIT_CODE));
            Assert.That(stdout, Does.Contain("before"), "what it printed until then is kept: the device's markers are there");
            Assert.That(stderr, Does.Contain("Error: Blender printed nothing and used no processor time"));
            Assert.That(started.Elapsed, Is.LessThan(PATIENCE));
        });
    }

    [Test]
    public async Task ASilentProcessThatComputesIsWaitedForTest()
    {
        // The limit is far below the time the work takes: only the processor's time speaks for the process.
        var watch = new BlenderStallWatch(TimeSpan.FromMilliseconds(600), TimeSpan.FromMilliseconds(200));
        var process = OperatingSystem.IsWindows() ? Shell() : new BlenderProcess("/usr/bin/awk", new RenderCapturingLogger());
        var work = OperatingSystem.IsWindows() ? "/d /c for /L %i in (1,1,1500000) do @rem" : "\"BEGIN { for (i = 0; i < 60000000; i++) x += i }\"";

        var (exitCode, _, _) = await process.RunAsync(work, CancellationToken.None, stallWatch: watch).WaitAsync(PATIENCE);

        Assert.That(exitCode, Is.Zero);
    }

    [Test]
    public void ACancelEndsTheProcessTest()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));

        Assert.That(async () => await Shell().RunAsync(Script("ping -n 120 127.0.0.1 >nul", "sleep 120"), cancel.Token).WaitAsync(PATIENCE),
            Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public void ALimitOfTimeStillEndsTheRunTest()
    {
        var exception = Assert.CatchAsync<InvalidOperationException>(async () =>
            await Shell().RunAsync(Script("ping -n 120 127.0.0.1 >nul", "sleep 120"), CancellationToken.None, TimeSpan.FromSeconds(1)).WaitAsync(PATIENCE));

        Assert.That(exception!.Message, Does.Contain("wall-clock limit"));
    }

    #endregion

    #region Tools

    private static BlenderProcess Shell()
    {
        return new BlenderProcess(OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sh", new RenderCapturingLogger());
    }

    private static string Script(string windows, string posix)
    {
        return OperatingSystem.IsWindows() ? $"/d /c {windows}" : $"-c \"{posix}\"";
    }

    #endregion
}
