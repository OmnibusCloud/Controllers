using System.Diagnostics;
using System.Globalization;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// The controller's programs end with the client: on Windows by their Job Object, on Linux and macOS because the groups
/// that still run are ended when the process ends.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofProcessTreesAliveTests
{
    #region Constants

    private static readonly TimeSpan SOON = TimeSpan.FromSeconds(10);

    #endregion

    #region Tests

    [Test]
    public async Task AProgramEndsWithTheClientThatIsQuitTest()
    {
        using var client = Process.Start(new ProcessStartInfo(ProofProcessPrograms.DotNet(), [typeof(ProofQuitHost).Assembly.Location, ProofTestProgram.QUIT]) { RedirectStandardOutput = true, UseShellExecute = false })!;
        var said = await client.StandardOutput.ReadLineAsync();
        await client.WaitForExitAsync();
        var id = int.Parse(said!, CultureInfo.InvariantCulture);

        var watch = Stopwatch.StartNew();
        while (Runs(id) && watch.Elapsed < SOON)
            await Task.Delay(50);

        Assert.That(Runs(id), Is.False, $"the program {id} would run for {ProofQuitHost.SECONDS} s and was ended with its client");
    }

    [Test]
    public void ATreeIsKnownWhileItRunsTest()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.That(ProofProcessTreesAlive.Count, Is.Zero, "a Job Object ends with its owner: nobody need know of it");
            return;
        }

        var before = ProofProcessTreesAlive.Count;
        using (ProofProcessTree.Start(ProofProcessPrograms.Shell("", "sleep 30", SOON)))
            Assert.That(ProofProcessTreesAlive.Count, Is.EqualTo(before + 1));

        Assert.That(ProofProcessTreesAlive.Count, Is.EqualTo(before), "its number may be another's soon");
    }

    #endregion

    #region Tools

    private static bool Runs(int id)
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
