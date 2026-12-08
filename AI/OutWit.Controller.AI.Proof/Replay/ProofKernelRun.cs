using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// <c>Proof.Kernel</c>'s program: the toolchain's second kernel, <c>nanoda_bin</c>, alone on the
/// solution's export, with the configuration Lean 4.36.0's <c>lake comparator</c> writes for it
/// (<c>Lake.Check.runExternalKernel</c>): the export by its path, not on its standard input; the
/// permitted axioms; an axiom outside them left out of the environment rather than refused at the
/// start (a declaration that uses it is refused); four threads; the Nat and String extensions of the
/// kernel. The permitted axioms are the effective policy's (<see cref="ProofConfirmPolicy"/>). The
/// controller starts nanoda itself on every platform (the comparator cannot start it on Windows), under
/// the same caps and sandbox as the comparator, its home and temporary folder the job's folder and
/// nothing but the toolchain's programs on its path. Its ending is read by its own table
/// (<see cref="ProofKernelEndings"/>).
/// </summary>
internal static class ProofKernelRun
{
    #region Constants

    /// <summary>nanoda's configuration, in the job's folder.</summary>
    public const string CONFIG = "nanoda.json";

    /// <summary>The program the documents name.</summary>
    public const string PROGRAM = "nanoda_bin";

    /// <summary>The version of nanoda the pinned Lean release carries, and the documents name.</summary>
    public const string VERSION = "0.4.17";

    /// <summary>The threads nanoda checks with, as the comparator starts it.</summary>
    public const int THREADS = 4;

    /// <summary>How much of the end of nanoda's standard error is kept: a panic of each thread, and the join.</summary>
    public const int ERROR_TAIL = 64 << 10;

    private const string PATH = "PATH";

    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false);

    #endregion

    #region Functions

    /// <summary>
    /// Runs nanoda on an export under the caps.
    /// </summary>
    /// <param name="means">What the machine puts around the tree.</param>
    /// <param name="setup">The toolchain.</param>
    /// <param name="folder">The job's folder.</param>
    /// <param name="export">The export.</param>
    /// <param name="policy">The effective axiom policy.</param>
    /// <param name="caps">The caps of the whole tree.</param>
    /// <param name="program">The program in nanoda's place; null: the toolchain's, which is what a node runs.</param>
    /// <param name="token">Cancels the run.</param>
    /// <returns>How it ran.</returns>
    /// <exception cref="IOException">The configuration could not be written.</exception>
    public static ProofReplayRun Run(ProofReplayMeans means, ProofLeanSetup setup, string folder, string export, ProofConfirmPolicy policy, ProofCapsData caps,
        IReadOnlyList<string>? program = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(setup);

        Directory.CreateDirectory(folder);
        var config = Path.Combine(folder, CONFIG);
        File.WriteAllText(config, Configuration(Path.GetFullPath(export), policy), UTF8);

        var environment = new Dictionary<string, string>(ProofLeanEnvironment.ForComparator(setup, folder), StringComparer.Ordinal) { [PATH] = setup.Bin };
        IReadOnlyList<string> command = program ?? [Program(setup)];
        var output = new ProofConfirmOutput();
        var launch = ProofReplayLaunch.Of(means, setup, folder, command[0], [.. command.Skip(1), config], environment, caps);
        var request = launch.Request;
        var process = launch.Read(ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = request.Program, Arguments = request.Arguments, Folder = request.Folder, Environment = request.Environment, WallCap = request.WallCap,
            MemoryCap = request.MemoryCap, Meter = request.Meter, ErrorTail = ERROR_TAIL
        }, output, token));
        var (execution, outcome, message) = ProofKernelEndings.Classify(process, output.Lines);
        return new ProofReplayRun { Process = process, Execution = execution, Outcome = outcome, Message = message, Sandbox = launch.Sandbox, Output = output.Lines };
    }

    /// <summary>
    /// nanoda's configuration as the comparator writes it, with the effective policy's axioms.
    /// </summary>
    /// <param name="export">The export, by its full path.</param>
    /// <param name="policy">The effective axiom policy.</param>
    /// <returns>The configuration, as JSON.</returns>
    public static string Configuration(string export, ProofConfirmPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(export);
        ArgumentNullException.ThrowIfNull(policy);

        return JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["use_stdin"] = false,
            ["export_file_path"] = export,
            ["permitted_axioms"] = policy.Ordered,
            ["unpermitted_axiom_hard_error"] = false,
            ["num_threads"] = THREADS,
            ["nat_extension"] = true,
            ["string_extension"] = true
        });
    }

    /// <summary>The toolchain's nanoda.</summary>
    /// <param name="setup">The toolchain.</param>
    /// <returns>Its full path.</returns>
    public static string Program(ProofLeanSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        return Path.Combine(setup.Bin, OperatingSystem.IsWindows() ? PROGRAM + ".exe" : PROGRAM);
    }

    #endregion
}
