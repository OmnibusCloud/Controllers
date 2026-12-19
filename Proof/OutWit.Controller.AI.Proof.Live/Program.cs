using OutWit.Controller.AI.Proof.Live.Commands;
using OutWit.Controller.AI.Proof.Live.Expect;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Live.Server;

namespace OutWit.Controller.AI.Proof.Live;

/// <summary>
/// The live client of the Proof controller. <c>diagnostics</c>, <c>prepare</c>, <c>preflight</c>,
/// <c>run</c>, <c>replay-preflight</c>, <c>replay</c> and <c>fetch</c> drive the controller's
/// bundled scripts on a real server through the public SDK, as a lab's application does;
/// <c>expect</c> works on a folder alone. Every line the tool prints is held to the rule that no
/// machine, node or folder of a machine is named (<see cref="ProofLiveGuard"/>). What a command
/// line can be refused for (its options, its folder, the environment and the addresses the key
/// would go to) is refused before any connection is made.
/// </summary>
public static class Program
{
    #region Functions

    /// <summary>
    /// Runs the tool.
    /// </summary>
    /// <param name="args">The command line.</param>
    /// <returns>The exit code (<see cref="ProofLiveExitCodes"/>).</returns>
    public static async Task<int> Main(string[] args)
    {
        var leaks = new ProofLiveLeaks(ProofLiveEnvironment.Names(Environment.GetEnvironmentVariable, Environment.MachineName));
        using var guard = new ProofLiveGuard(Console.Out, leaks);

        // The first Ctrl+C stops the work: the waiting for a job, which goes on on the server, and a
        // transfer; the command says what it stopped. The second ends the tool at once.
        using var interrupt = new ProofLiveInterrupt();
        ConsoleCancelEventHandler press = (_, key) =>
        {
            key.Cancel = interrupt.Press();
            Console.Error.WriteLine(key.Cancel ? "stopping (Ctrl+C); Ctrl+C again ends the tool at once" : "ended (Ctrl+C a second time)");
        };
        Console.CancelKeyPress += press;

        try
        {
            var code = await RunAsync(args, guard, leaks, Environment.GetEnvironmentVariable, ConnectAsync, interrupt.Token);
            guard.Flush();
            return code == ProofLiveExitCodes.OK && guard.Withheld > 0 ? ProofLiveExitCodes.ALARM : code;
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
    /// <param name="output">Where the lines go.</param>
    /// <param name="leaks">The rule of what no line and no document may name; what the command line names is allowed in it.</param>
    /// <param name="variable">Gives the value of an environment variable by its name, or null.</param>
    /// <param name="connect">Connects to the server the environment names.</param>
    /// <param name="ct">Stops the work.</param>
    /// <returns>The exit code.</returns>
    internal static async Task<int> RunAsync(IReadOnlyList<string> args, TextWriter output, ProofLiveLeaks leaks, Func<string, string?> variable,
        Func<ProofLiveEnvironment, TextWriter, CancellationToken, Task<IProofLiveServer>> connect, CancellationToken ct)
    {
        var arguments = ProofLiveArguments.Parse(args, out var error);
        if (arguments == null)
        {
            if (error == null)
            {
                ProofLiveUsage.Write(output);
                return ProofLiveExitCodes.OK;
            }

            output.WriteLine(error);
            output.WriteLine();
            ProofLiveUsage.Write(output);
            return ProofLiveExitCodes.USAGE;
        }

        // What the operator named is the operator's: it may be printed back.
        leaks.Allow(arguments.Output);
        foreach (var input in arguments.Inputs)
            leaks.Allow(input);

        try
        {
            return await DispatchAsync(arguments, output, leaks, variable, connect, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            output.WriteLine($"stopped (Ctrl+C): {arguments.Word} did not finish");
            return ProofLiveExitCodes.STOPPED;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            output.WriteLine($"{exception.GetType().Name}: {exception.Message}");
            return ProofLiveExitCodes.ERROR;
        }
    }

    #endregion

    #region Tools

    private static async Task<int> DispatchAsync(ProofLiveArguments arguments, TextWriter output, ProofLiveLeaks leaks, Func<string, string?> variable,
        Func<ProofLiveEnvironment, TextWriter, CancellationToken, Task<IProofLiveServer>> connect, CancellationToken ct)
    {
        if (arguments.Verb == ProofLiveVerb.Expect)
            return new ProofLiveExpect(output, leaks).Run(arguments.Inputs[0], arguments.Inputs[1]);

        if (arguments.Verb != ProofLiveVerb.Fetch && arguments.Inputs.FirstOrDefault(input => !File.Exists(input)) is { } absent)
        {
            output.WriteLine($"the file {absent} is not there");
            return ProofLiveExitCodes.USAGE;
        }

        // The folder of the documents is held before a connection: nothing is sent for a folder that cannot take them.
        var folder = Folder(arguments);
        if (folder != null && !ProofLiveFolder.Prepare(folder, out var unusable))
        {
            output.WriteLine($"{unusable}; nothing was sent");
            return ProofLiveExitCodes.USAGE;
        }

        leaks.Allow(folder);
        try
        {
            var environment = ProofLiveEnvironment.Read(variable, out var refused);
            if (environment == null)
            {
                output.WriteLine(refused);
                return ProofLiveExitCodes.USAGE;
            }

            var server = await connect(environment, output, ct);
            try
            {
                var session = new ProofLiveSession(server, output, leaks);
                return arguments.Verb switch
                {
                    ProofLiveVerb.Diagnostics => await new ProofLiveDiagnostics(session).RunAsync(arguments.Output, ct),
                    ProofLiveVerb.Prepare => await new ProofLivePrepare(session).RunAsync(arguments.Profile, ct),
                    ProofLiveVerb.Preflight => await new ProofLivePreflight(session).RunAsync(arguments.Inputs[0], arguments.CheckOptions, folder, ct),
                    ProofLiveVerb.ReplayPreflight => await new ProofLiveReplayPreflight(session).RunAsync(arguments.Inputs[0], arguments.Inputs[1], arguments.Inputs[2],
                        arguments.ReplayOptions, folder, ct),
                    ProofLiveVerb.Run => await new ProofLiveRun(session).RunAsync(arguments.Inputs[0], arguments.CheckOptions, folder!, ct),
                    ProofLiveVerb.Replay => await new ProofLiveRun(session).ReplayAsync(arguments.Inputs[0], arguments.Inputs[1], arguments.Inputs[2], arguments.ReplayOptions, folder!, ct),
                    _ => await new ProofLiveRun(session).FetchAsync(arguments.Job!.Value, folder!, ct)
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
                ProofLiveFolder.RemoveIfEmpty(folder);
        }
    }

    /// <summary>The folder a verb writes into: the one named, or a run's, a replay's or a fetch's own; none for a verb that writes nothing.</summary>
    private static string? Folder(ProofLiveArguments arguments)
    {
        return arguments.Verb switch
        {
            ProofLiveVerb.Run => arguments.Output ?? ProofLiveRun.DefaultFolder("proof-run-"),
            ProofLiveVerb.Replay => arguments.Output ?? ProofLiveRun.DefaultFolder("proof-replay-"),
            ProofLiveVerb.Fetch => arguments.Output ?? ProofLiveRun.FetchFolder(arguments.Job!.Value),
            ProofLiveVerb.Preflight or ProofLiveVerb.ReplayPreflight => arguments.Output,
            _ => null
        };
    }

    private static async Task<IProofLiveServer> ConnectAsync(ProofLiveEnvironment environment, TextWriter output, CancellationToken ct)
    {
        return await ProofLiveServerCloud.ConnectAsync(environment, output, ct);
    }

    #endregion
}
