using System.Diagnostics;
using System.Globalization;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The test assembly run as a program: one preparation of a profile in a process of its own, as a
/// node's client runs it. Two can run at once, and one can end itself in the middle of a step as a
/// client that is killed does: at once, with nothing cleaned up.
/// <code>
/// dotnet OutWit.Controller.AI.Proof.Tests.dll prepare --root FOLDER [--library FILE] [--use Check|Confirm] [--kill PART:STAGE:WHEN]
/// dotnet OutWit.Controller.AI.Proof.Tests.dll prepare --root FOLDER --sample ADDRESS [--kill PART:STAGE:WHEN]
/// </code>
/// The first form prepares the <c>check</c> profile; with a file, the library's archive comes from it
/// through a server on the loopback address, held to the same pins; for confirmations alone it needs no
/// library. The second prepares the small
/// profile of the tests, from a test's server, with stand-ins of the toolchain's programs. WHEN is a
/// share of the step's bytes (<c>50%</c>) or a time after the step began (<c>3s</c>). It writes the
/// report, and ends with 0 when the profile is held.
/// </summary>
internal static class ProofProfileHost
{
    #region Constants

    /// <summary>How a process that ended itself is told from one that failed: it wrote this line first.</summary>
    public const string KILLED = "ending this process now";

    #endregion

    #region Functions

    /// <summary>Runs a preparation.</summary>
    /// <param name="arguments">The arguments, the program's name first.</param>
    /// <returns>0: the profile is held; 1: it is not; 64: the arguments were not understood.</returns>
    public static async Task<int> RunAsync(string[] arguments)
    {
        if (arguments.Length < 3)
        {
            Console.Error.WriteLine("prepare --root FOLDER [--library FILE | --sample ADDRESS] [--use Check|Confirm] [--kill PART:STAGE:WHEN]");
            return 64;
        }

        var options = arguments.Skip(1).Chunk(2).ToDictionary(pair => pair[0], pair => pair[1], StringComparer.Ordinal);
        using var server = new ProofProfileServer();
        using var fetcher = new ProofProfileFetcher();
        var sample = options.TryGetValue("--sample", out var address) ? new ProofProfileSample() : null;
        var set = sample?.Set(address + "toolchain-1", address + "library-1") ?? ProofProfileReal.Set(server, options.GetValueOrDefault("--library"));
        var store = new ProofProfileStore(new ProofProfileRootFixed(options["--root"]));
        var preparation = new ProofProfilePreparation(set, store, fetcher, sample == null ? null : new ProofProfileToolsFake(sample));

        var watch = Stopwatch.StartNew();
        var use = Enum.Parse<ProofProfileUse>(options.GetValueOrDefault("--use", nameof(ProofProfileUse.Check)));
        using var answer = await preparation.RunAsync(Progress(options.GetValueOrDefault("--kill")), CancellationToken.None, use);
        foreach (var line in answer.Report.Lines())
            Console.WriteLine(line);

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{(answer.IsReady ? "held" : "not held: " + answer.Reason)}; {watch.Elapsed.TotalSeconds:F1} s in all, {answer.Report.FetchedBytes} bytes fetched"));
        return answer.IsReady ? 0 : 1;
    }

    /// <summary>
    /// Starts the program from a test.
    /// </summary>
    /// <param name="arguments">Its arguments.</param>
    /// <returns>The process; its output is the caller's to read.</returns>
    public static Process Start(params string[] arguments)
    {
        return Start(typeof(ProofProfileHost).Assembly.Location, arguments);
    }

    /// <summary>
    /// Starts a copy of the program from a test.
    /// </summary>
    /// <param name="assembly">The copy of the test assembly.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <returns>The process; its output is the caller's to read.</returns>
    public static Process Start(string assembly, string[] arguments)
    {
        var dotnet = Path.Combine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", "..", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
        return Process.Start(new ProcessStartInfo(File.Exists(dotnet) ? Path.GetFullPath(dotnet) : "dotnet", [assembly, .. arguments])
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        })!;
    }

    #endregion

    #region Tools

    private static ProofProfileProgressLog Progress(string? kill)
    {
        if (kill == null)
            return new ProofProfileProgressLog();

        var parts = kill.Split(':');
        var (part, stage) = (Enum.Parse<ProofProfilePartKind>(parts[0]), Enum.Parse<ProofProfileStage>(parts[1]));
        var figure = double.Parse(parts[2][..^1], CultureInfo.InvariantCulture);
        var share = parts[2].EndsWith('%') ? figure / 100 : 2;
        return new ProofProfileProgressLog
        {
            OnStep = (at, step) =>
            {
                if (at == part && step == stage && share > 1)
                    _ = Task.Delay(TimeSpan.FromSeconds(figure)).ContinueWith(_ => End(kill), TaskScheduler.Default);
            },
            OnBytes = (at, step, done, total) =>
            {
                if (at == part && step == stage && done >= share * total)
                    End(kill);
            }
        };
    }

    private static void End(string kill)
    {
        Console.WriteLine($"{KILLED}: {kill}");
        Console.Out.Flush();
        Process.GetCurrentProcess().Kill();
    }

    #endregion
}
