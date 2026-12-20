using System.Diagnostics;
using System.Globalization;
using OutWit.Controller.AI.Verify.Model;
using OutWit.Controller.AI.Verify.Sandbox;

namespace OutWit.Controller.AI.Verify.Tests.Sandbox;

/// <summary>
/// What a language runtime leaves in the process once it is compiled. The sandbox lives as long as the
/// node, so this is memory its owner does not get back: the machine code has to stay, what compiling it
/// took must not.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class VerifyRuntimeMemoryTests : VerifySandboxTestBase
{
    #region Constants

    // CPython is 32 MB of code. An engine that compiled it and lives on keeps 150 MB with two compiler
    // threads, 180 with four and 450 with thirty-two, the code included.
    private const double PYTHON_BOUND_MB = 110;

    private const double MEGABYTE = 1024 * 1024;

    #endregion

    #region Tests

    [Test]
    public void PythonLeavesItsCodeAndNotWhatCompilingItTookTest()
    {
        using var sandbox = new VerifyWasmSandbox();
        var before = PrivateMegabytes();

        var result = sandbox.Execute(Python, PythonTask("print(1)"), VerifySandboxDefaults.Resolve(null, null));
        var kept = PrivateMegabytes() - before;

        TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"CPython compiled and run once: {kept:F0} MB of private memory kept, {Environment.ProcessorCount} processors"));
        Assert.That(result.Verdict, Is.EqualTo(VerifyVerdict.Pass), result.Stderr);
        Assert.That(kept, Is.LessThan(PYTHON_BOUND_MB));
    }

    #endregion

    #region Tools

    /// <summary>The memory that is this process's alone: on Linux the resident pages of no file, elsewhere what the system calls private.</summary>
    private static double PrivateMegabytes()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);

        if (OperatingSystem.IsLinux())
        {
            var line = File.ReadLines("/proc/self/status").Single(me => me.StartsWith("RssAnon:", StringComparison.Ordinal));
            return long.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^2], CultureInfo.InvariantCulture) / 1024.0;
        }

        using var process = Process.GetCurrentProcess();
        return (OperatingSystem.IsWindows() ? process.PrivateMemorySize64 : process.WorkingSet64) / MEGABYTE;
    }

    #endregion
}
