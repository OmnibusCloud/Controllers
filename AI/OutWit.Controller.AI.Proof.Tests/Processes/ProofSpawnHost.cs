using System.Diagnostics;
using System.Globalization;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// A program that starts a child the moment it runs, for the tests of the process tree: it starts the
/// platform's shell waiting for a while, writes the child's process number on a line of its own, and
/// waits for the child to end.
/// <code>
/// dotnet OutWit.Controller.AI.Proof.Tests.dll spawn SECONDS
/// </code>
/// </summary>
internal static class ProofSpawnHost
{
    #region Functions

    /// <summary>Starts the child and waits for it.</summary>
    /// <param name="arguments">The arguments, the program's name first.</param>
    /// <returns>0: the child ended; 1: it could not be started.</returns>
    public static async Task<int> RunAsync(string[] arguments)
    {
        var seconds = int.Parse(arguments[1], CultureInfo.InvariantCulture);
        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ping.exe"), ["-n", (seconds + 1).ToString(CultureInfo.InvariantCulture), "127.0.0.1"])
            : new ProcessStartInfo("/bin/sleep", [seconds.ToString(CultureInfo.InvariantCulture)]);
        start.UseShellExecute = false;
        start.RedirectStandardOutput = true;

        using var child = Process.Start(start);
        if (child == null)
            return 1;

        Console.Out.WriteLine(child.Id.ToString(CultureInfo.InvariantCulture));
        Console.Out.Flush();
        await child.WaitForExitAsync().ConfigureAwait(false);
        return 0;
    }

    #endregion
}
