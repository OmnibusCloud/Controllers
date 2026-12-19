using System.Diagnostics;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The programs of the machine the round trips of the job documents run: its Python and its C++
/// compiler, found on the path (a launcher of the Windows store is none), and one run of a program
/// with its output and a bound of time.
/// </summary>
internal static class ProofHostPrograms
{
    #region Constants

    private const string WINDOWS_STORE = "WindowsApps";

    private static readonly TimeSpan BOUND = TimeSpan.FromMinutes(2);

    #endregion

    #region Functions

    /// <summary>The machine's Python; null when there is none.</summary>
    public static string? Python()
    {
        return Find(OperatingSystem.IsWindows() ? ["python.exe", "python3.exe"] : ["python3", "python"]);
    }

    /// <summary>The machine's C++ compiler (g++ or clang++); null when there is none.</summary>
    public static string? Compiler()
    {
        return Find(OperatingSystem.IsWindows() ? ["g++.exe", "clang++.exe"] : ["g++", "clang++", "c++"]);
    }

    /// <summary>Runs a program and gives its exit code and what it wrote, standard output and error apart.</summary>
    /// <exception cref="TimeoutException">The program ran past its bound; it was ended.</exception>
    public static (int Exit, string Output, string Error) Run(string program, IEnumerable<string> arguments, string? input = null)
    {
        var start = new ProcessStartInfo(program)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{Path.GetFileName(program)} did not start");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (input is not null)
            process.StandardInput.Write(input);

        process.StandardInput.Close();
        if (!process.WaitForExit(BOUND))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"{Path.GetFileName(program)} ran past {BOUND}");
        }

        return (process.ExitCode, output.Result, error.Result);
    }

    #endregion

    #region Tools

    private static string? Find(string[] names)
    {
        foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            if (folder.Contains(WINDOWS_STORE, StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (var name in names)
            {
                var candidate = Path.Combine(folder.Trim('"'), name);
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        return null;
    }

    #endregion
}
