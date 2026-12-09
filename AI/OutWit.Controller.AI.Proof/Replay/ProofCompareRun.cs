using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// <c>Proof.Compare</c>'s program: the toolchain's comparator judges the solution's export against the
/// challenge's export, <c>lake comparator --config comparator.json --challenge-from-export
/// --solution-from-export --inadvisably-no-sandbox</c>. Its configuration names the main theorems,
/// the effective axiom policy (the job's axioms without <c>sorryAx</c> and without the axioms of a
/// native evaluation: <see cref="ProofConfirmPolicy"/>) and no kernel but Lean's own
/// (<c>enable_nanoda</c> false). It checks the statement, audits the axioms, then replays the whole
/// closure with Lean's kernel. Its own sandbox is off: it would wrap the kernel and not the parse
/// of both exports, and leave the host's sockets under <c>/run</c> reachable; ours wraps the whole
/// tree where the machine has it (<see cref="ProofReplayLaunch"/>). The controller's own <c>which</c>
/// comes first on its path, and its home and temporary folder are the job's folder. Its ending is read
/// by the one table of the comparator's endings that confirmations read too (<see cref="ProofConfirmEndings"/>).
/// </summary>
internal static class ProofCompareRun
{
    #region Constants

    /// <summary>The comparator's configuration, in the job's folder.</summary>
    public const string CONFIG = "comparator.json";

    /// <summary>The program the documents name.</summary>
    public const string PROGRAM = "lake comparator";

    /// <summary>The challenge's module the configuration names: it names modules even when both exports are given (it then builds none).</summary>
    public const string CHALLENGE_MODULE = "Challenge";

    /// <summary>The solution's module the configuration names.</summary>
    public const string SOLUTION_MODULE = "Solution";

    private const string COMPARATOR = "comparator";
    private const string CONFIG_OPTION = "--config";
    private const string CHALLENGE_OPTION = "--challenge-from-export";
    private const string SOLUTION_OPTION = "--solution-from-export";
    private const string NO_SANDBOX_OPTION = "--inadvisably-no-sandbox";

    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false);

    #endregion

    #region Functions

    /// <summary>
    /// Runs the comparator on two exports under the caps.
    /// </summary>
    /// <param name="means">What the machine puts around the tree.</param>
    /// <param name="setup">The toolchain and the controller's <c>which</c>.</param>
    /// <param name="folder">The job's folder.</param>
    /// <param name="challenge">The challenge's export.</param>
    /// <param name="solution">The solution's export.</param>
    /// <param name="theorems">The main theorems.</param>
    /// <param name="policy">The effective axiom policy.</param>
    /// <param name="caps">The caps of the whole tree.</param>
    /// <param name="token">Cancels the run.</param>
    /// <returns>How it ran.</returns>
    /// <exception cref="IOException">The configuration could not be written.</exception>
    public static ProofReplayRun Run(ProofReplayMeans means, ProofLeanSetup setup, string folder, string challenge, string solution, IReadOnlyList<string> theorems,
        ProofConfirmPolicy policy, ProofCapsData caps, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(setup);

        Directory.CreateDirectory(folder);
        var config = Path.Combine(folder, CONFIG);
        File.WriteAllText(config, Configuration(theorems, policy), UTF8);

        var output = new ProofConfirmOutput();
        var launch = ProofReplayLaunch.Of(means, setup, folder, setup.Comparator.Length > 0 ? setup.Comparator : setup.Lake,
            [.. setup.ComparatorArguments, COMPARATOR, CONFIG_OPTION, config, CHALLENGE_OPTION, Path.GetFullPath(challenge), SOLUTION_OPTION, Path.GetFullPath(solution), NO_SANDBOX_OPTION],
            ProofLeanEnvironment.ForComparator(setup, folder), caps);
        var process = launch.Read(ProofProcessRunner.Run(launch.Request, output, token));
        var (execution, outcome, message) = ProofConfirmEndings.Classify(process, output.Lines, output.Unreadable);
        return new ProofReplayRun { Process = process, Execution = execution, Outcome = outcome, Message = message, Sandbox = launch.Sandbox, Output = output.Lines };
    }

    /// <summary>
    /// The comparator's configuration: the main theorems in the job's order, the policy's axioms in
    /// the order an export's targets name them, no kernel but Lean's own.
    /// </summary>
    /// <param name="theorems">The main theorems.</param>
    /// <param name="policy">The effective axiom policy.</param>
    /// <returns>The configuration, as JSON.</returns>
    public static string Configuration(IReadOnlyList<string> theorems, ProofConfirmPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(theorems);
        ArgumentNullException.ThrowIfNull(policy);

        return JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["challenge_module"] = CHALLENGE_MODULE,
            ["solution_module"] = SOLUTION_MODULE,
            ["theorem_names"] = theorems,
            ["permitted_axioms"] = policy.Ordered,
            ["enable_nanoda"] = false
        });
    }

    #endregion
}
