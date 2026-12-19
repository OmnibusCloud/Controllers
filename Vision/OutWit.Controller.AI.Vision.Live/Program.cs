using OutWit.Controller.AI.Vision.Live.Commands;
using OutWit.Controller.AI.Vision.Live.Leaks;
using OutWit.Controller.AI.Vision.Live.Server;

namespace OutWit.Controller.AI.Vision.Live;

/// <summary>
/// The live client of the Vision controller. <c>preflight</c>, <c>preview</c>, <c>dataset</c> and <c>fetch</c> drive the
/// controller's bundled scripts on a real server through the public SDK, as a lab's application does; <c>check</c> and
/// <c>leaks</c> work on a folder alone. Every line the tool prints is held to the rule that no machine, node or folder of
/// a machine is named (<see cref="VisionLiveGuard"/>), with the names of the file the command line names. What a command
/// line can be refused for (its options, its inputs, its folder, the environment and the addresses the key would go to)
/// is refused before any connection is made.
/// </summary>
public static class Program
{
    #region Functions

    /// <summary>
    /// Runs the tool.
    /// </summary>
    /// <param name="args">The command line.</param>
    /// <returns>The exit code (<see cref="VisionLiveExitCodes"/>).</returns>
    public static async Task<int> Main(string[] args)
    {
        // The first Ctrl+C stops the work: the waiting for a job, which goes on on the server, and a transfer; the command
        // says what it stopped. The second ends the tool at once.
        using var interrupt = new VisionLiveInterrupt();
        ConsoleCancelEventHandler press = (_, key) =>
        {
            key.Cancel = interrupt.Press();
            Console.Error.WriteLine(key.Cancel ? "stopping (Ctrl+C); Ctrl+C again ends the tool at once" : "ended (Ctrl+C a second time)");
        };
        Console.CancelKeyPress += press;

        try
        {
            return await RunAsync(args, Console.Out, Environment.MachineName, Environment.GetEnvironmentVariable, ConnectAsync, interrupt.Token);
        }
        finally
        {
            Console.CancelKeyPress -= press;
        }
    }

    /// <summary>
    /// Runs a command line.
    /// </summary>
    /// <param name="args">The command line.</param>
    /// <param name="console">Where the lines go, through the guard.</param>
    /// <param name="machine">This machine's name, always looked for.</param>
    /// <param name="variable">Gives the value of an environment variable by its name, or null.</param>
    /// <param name="connect">Connects to the server the environment names.</param>
    /// <param name="ct">Stops the work.</param>
    /// <returns>The exit code.</returns>
    internal static async Task<int> RunAsync(IReadOnlyList<string> args, TextWriter console, string machine, Func<string, string?> variable,
        Func<VisionLiveEnvironment, TextWriter, CancellationToken, Task<IVisionLiveServer>> connect, CancellationToken ct)
    {
        var arguments = VisionLiveArguments.Parse(args, out var error);
        if (arguments == null)
        {
            if (error == null)
            {
                VisionLiveUsage.Write(console);
                return VisionLiveExitCodes.OK;
            }

            console.WriteLine(error);
            console.WriteLine();
            VisionLiveUsage.Write(console);
            return VisionLiveExitCodes.USAGE;
        }

        var names = VisionLiveNames.Read(arguments.NamesFile, machine, out var unreadable);
        if (names == null)
        {
            console.WriteLine(unreadable);
            return VisionLiveExitCodes.USAGE;
        }

        var leaks = new VisionLiveLeaks(names);
        using var guard = new VisionLiveGuard(console, leaks);

        // What the operator named is the operator's: it may be printed back.
        leaks.Allow(arguments.Output);
        foreach (var input in arguments.Inputs)
            leaks.Allow(input);
        foreach (var path in new[] { arguments.NamesFile, arguments.Expected, arguments.Manifest, arguments.Template, arguments.Python })
            leaks.Allow(path);

        int code;
        try
        {
            code = await DispatchAsync(arguments, guard, leaks, variable, connect, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            guard.WriteLine($"stopped (Ctrl+C): {arguments.Word} did not finish");
            code = VisionLiveExitCodes.STOPPED;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            guard.WriteLine($"{exception.GetType().Name}: {exception.Message}");
            code = VisionLiveExitCodes.ERROR;
        }

        guard.Flush();
        return code == VisionLiveExitCodes.OK && guard.Withheld > 0 ? VisionLiveExitCodes.ALARM : code;
    }

    #endregion

    #region Tools

    private static async Task<int> DispatchAsync(VisionLiveArguments arguments, TextWriter output, VisionLiveLeaks leaks, Func<string, string?> variable,
        Func<VisionLiveEnvironment, TextWriter, CancellationToken, Task<IVisionLiveServer>> connect, CancellationToken ct)
    {
        switch (arguments.Verb)
        {
            case VisionLiveVerb.Check:
                return new VisionLiveCheck(output, leaks).Run(arguments);
            case VisionLiveVerb.Leaks:
                return new VisionLiveLeaksCommand(output, leaks).Run(arguments.Inputs[0]);
        }

        if (arguments.Verb != VisionLiveVerb.Fetch && arguments.Inputs.FirstOrDefault(input => !File.Exists(input)) is { } absent)
        {
            output.WriteLine($"the file {absent} is not there");
            return VisionLiveExitCodes.USAGE;
        }

        if (arguments.Python != null && arguments.Python.Contains(Path.DirectorySeparatorChar) && !File.Exists(arguments.Python))
        {
            output.WriteLine($"the file {arguments.Python} is not there");
            return VisionLiveExitCodes.USAGE;
        }

        // The folder is held before a connection: nothing is sent for a folder that cannot take what comes back.
        var folder = Folder(arguments);
        if (folder != null && !VisionLiveFolder.Prepare(folder, out var unusable))
        {
            output.WriteLine($"{unusable}; nothing was sent");
            return VisionLiveExitCodes.USAGE;
        }

        leaks.Allow(folder);
        try
        {
            var environment = VisionLiveEnvironment.Read(variable, out var refused);
            if (environment == null)
            {
                output.WriteLine(refused);
                return VisionLiveExitCodes.USAGE;
            }

            var server = await connect(environment, output, ct);
            try
            {
                var session = new VisionLiveSession(server, output, leaks);
                return arguments.Verb switch
                {
                    VisionLiveVerb.Preflight => await new VisionLivePreflight(session).RunAsync(arguments.Inputs[0], arguments.Inputs[1], arguments.Options, folder, ct),
                    VisionLiveVerb.Preview => await new VisionLiveRun(session).RunAsync(VisionLiveRun.PREVIEW_SCRIPT, arguments.Inputs[0], arguments.Inputs[1], arguments.Options, folder!,
                        arguments, ct),
                    VisionLiveVerb.Dataset => await new VisionLiveRun(session).RunAsync(VisionLiveRun.DATASET_SCRIPT, arguments.Inputs[0], arguments.Inputs[1], arguments.Options, folder!,
                        arguments, ct),
                    _ => await new VisionLiveRun(session).FetchAsync(arguments.Job!.Value, folder!, arguments, ct)
                };
            }
            finally
            {
                if (server is IAsyncDisposable disposable)
                    await disposable.DisposeAsync();
            }
        }
        finally
        {
            if (folder != null)
                VisionLiveFolder.RemoveIfEmpty(folder);
        }
    }

    /// <summary>The folder a verb writes into: the one named, or a run's or a fetch's own; none for a preflight not asked to save.</summary>
    private static string? Folder(VisionLiveArguments arguments)
    {
        return arguments.Verb switch
        {
            VisionLiveVerb.Preview => arguments.Output ?? VisionLiveFolder.DefaultFolder("vision-preview-"),
            VisionLiveVerb.Dataset => arguments.Output ?? VisionLiveFolder.DefaultFolder("vision-dataset-"),
            VisionLiveVerb.Fetch => arguments.Output ?? VisionLiveFolder.FetchFolder(arguments.Job!.Value),
            VisionLiveVerb.Preflight => arguments.Output,
            _ => null
        };
    }

    private static async Task<IVisionLiveServer> ConnectAsync(VisionLiveEnvironment environment, TextWriter output, CancellationToken ct)
    {
        return await VisionLiveServerCloud.ConnectAsync(environment, output, ct);
    }

    #endregion
}
