using System.Runtime.InteropServices;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Processes;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Programs of the platform the tests run on, for the tests of the process runner: the shell
/// (<c>cmd.exe</c> on Windows, <c>/bin/sh</c> elsewhere), and for what a shell cannot do, a
/// program that holds memory: on Windows the test assembly itself (<see cref="ProofMemoryHost"/>; PowerShell takes
/// half a minute and more to start on a hosted build runner), Perl on Linux and macOS.
/// </summary>
internal static class ProofProcessPrograms
{
    #region Constants

    private const string SYSTEM_ROOT = "SystemRoot";
    private const string PATH = "PATH";

    #endregion

    #region Functions

    /// <summary>A request that runs a line of the platform's shell.</summary>
    /// <param name="windows">The line for <c>cmd.exe /c</c>.</param>
    /// <param name="posix">The line for <c>/bin/sh -c</c>.</param>
    /// <param name="cap">The wall-clock cap.</param>
    /// <param name="folder">The folder it runs in; null: the temporary folder.</param>
    /// <returns>The request.</returns>
    public static ProofProcessRequest Shell(string windows, string posix, TimeSpan cap, string? folder = null)
    {
        return OperatingSystem.IsWindows()
            ? Request(Path.Combine(Environment.SystemDirectory, "cmd.exe"), ["/d", "/c", windows], cap, folder)
            : Request("/bin/sh", ["-c", posix], cap, folder);
    }

    /// <summary>A request that holds about this many mebibytes of memory for a while, then ends.</summary>
    /// <param name="mebibytes">The memory.</param>
    /// <param name="seconds">How long it holds it.</param>
    /// <param name="cap">The wall-clock cap.</param>
    /// <returns>The request.</returns>
    public static ProofProcessRequest Hold(int mebibytes, int seconds, TimeSpan cap)
    {
        if (OperatingSystem.IsWindows())
            return Request(DotNet(), [typeof(ProofMemoryHost).Assembly.Location, ProofTestProgram.HOLD, $"{mebibytes}", $"{seconds}"], cap, null);

        return Request("/usr/bin/perl", ["-e", $"my $x = 'a' x ({mebibytes} * 1024 * 1024); sleep {seconds};"], cap, null);
    }

    /// <summary>A request that runs the test assembly as one of its programs (<see cref="ProofTestProgram"/>).</summary>
    /// <param name="arguments">The program's name and its arguments.</param>
    /// <param name="cap">The wall-clock cap.</param>
    /// <returns>The request.</returns>
    public static ProofProcessRequest TestProgram(IReadOnlyList<string> arguments, TimeSpan cap)
    {
        return Request(DotNet(), [typeof(ProofMemoryHost).Assembly.Location, .. arguments], cap, null);
    }

    /// <summary>The program that runs an assembly: the one of the runtime the tests run on.</summary>
    /// <returns>Its path; its name alone when it is not where it is installed.</returns>
    public static string DotNet()
    {
        var program = Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
        return File.Exists(program) ? Path.GetFullPath(program) : "dotnet";
    }

    /// <summary>The environment every test program gets: the system's programs on the path, and on Windows the system's folder, which its programs need.</summary>
    /// <returns>The variables.</returns>
    public static Dictionary<string, string> Base()
    {
        var variables = new Dictionary<string, string>(StringComparer.Ordinal) { [PATH] = OperatingSystem.IsWindows() ? Environment.SystemDirectory : "/usr/bin:/bin" };
        if (OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable(SYSTEM_ROOT) is { Length: > 0 } root)
            variables[SYSTEM_ROOT] = root;

        return variables;
    }

    #endregion

    #region Tools

    private static ProofProcessRequest Request(string program, IReadOnlyList<string> arguments, TimeSpan cap, string? folder)
    {
        return new ProofProcessRequest
        {
            Program = program,
            Arguments = arguments,
            Folder = folder ?? Path.GetTempPath(),
            Environment = Base(),
            WallCap = cap
        };
    }

    #endregion
}
