using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Statement;

/// <summary>
/// One statement check without kernels: the program of the statement check
/// (<see cref="Profile.ProofProfilePartStatementCheck"/>), built with the pinned toolchain, judges an export
/// against the challenge's export. Its configuration is the one <c>lake comparator</c> is given for the same
/// judgement: the theorems, the policy's axioms in the order an export's targets name them, no kernel. It takes
/// its share of the machine from the admission (by the exports' sizes), runs under the caps on its whole process
/// tree with a cleared environment, and its ending is read by <see cref="ProofStatementCheckEndings"/>, its
/// message normalised.
/// </summary>
internal static class ProofStatementCheckRun
{
    #region Constants

    /// <summary>The configuration, in the check's folder.</summary>
    public const string CONFIG = "comparator.json";

    private const string CONFIG_OPTION = "--config";
    private const string CHALLENGE_OPTION = "--challenge-from-export";
    private const string SOLUTION_OPTION = "--solution-from-export";

    // The configuration names modules because its form wants them; with both exports given nothing is built.
    private const string CHALLENGE_MODULE = "Challenge";
    private const string SOLUTION_MODULE = "Solution";

    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false);

    #endregion

    #region Functions

    /// <summary>
    /// Checks one export.
    /// </summary>
    /// <param name="setup">The pinned toolchain, with the program of the statement check in the place of its comparator.</param>
    /// <param name="request">What to check.</param>
    /// <param name="admission">The admission the program takes its share from; null: the process's own.</param>
    /// <param name="token">Ends the program and its whole tree.</param>
    /// <returns>What it came to; it never throws for what the program does.</returns>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    public static ProofStatementCheckResult Run(ProofLeanSetup setup, ProofStatementCheckRequest request, ProofDegreeAdmission? admission = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(request);

        var roots = ProofCheckRoots.For(setup, request.Folder, request.Folder);
        if (token.IsCancellationRequested)
            return NotRun(ProofResultWords.CANCELLED, "");

        using var share = (admission ?? ProofDegreeAdmission.Shared).Enter(request.Share, token);
        if (!share.IsAdmitted)
        {
            return share.Outcome == ProofDegreeShareOutcome.Cancelled
                ? NotRun(ProofResultWords.CANCELLED, "")
                : NotRun(ProofResultWords.UNSUPPORTED, ProofCheckMessages.Normalise("the machine cannot hold the statement check: " + share.Reason, roots));
        }

        Directory.CreateDirectory(request.Folder);
        var config = Path.Combine(request.Folder, CONFIG);
        File.WriteAllText(config, Configuration(request), UTF8);

        var output = new ProofConfirmOutput();
        // It reads exports made from a stranger's compiled files: in the sandbox and the scope where the machine has them.
        var launch = ProofCompiledLaunch.Of(request.Means, setup, new ProofProcessRequest
        {
            Program = setup.Comparator,
            Arguments = [CONFIG_OPTION, config, CHALLENGE_OPTION, Path.GetFullPath(request.Challenge), SOLUTION_OPTION, Path.GetFullPath(request.Solution)],
            Folder = request.Folder,
            Environment = Environment(setup, request.Folder),
            WallCap = request.WallCap,
            MemoryCap = request.MemoryCap
        }, [Path.GetDirectoryName(Path.GetFullPath(setup.Comparator)) ?? "", request.Solution, request.Challenge]);
        var process = launch.Read(ProofProcessRunner.Run(launch.Request, output, token));

        var (execution, outcome, message, axioms) = ProofStatementCheckEndings.Classify(process, output.Lines, output.Unreadable);
        return new ProofStatementCheckResult
        {
            Execution = execution,
            Outcome = outcome,
            Message = ProofCheckMessages.Normalise(message, roots),
            AxiomsUsed = axioms,
            ExitCode = process.ExitCode,
            Signal = process.Signal,
            Seconds = process.Seconds,
            PeakMemory = process.PeakMemory,
            Sandbox = launch.Sandbox
        };
    }

    /// <summary>
    /// The configuration: the theorems, the policy's axioms in the order an export's targets name them, no
    /// kernel but none at all (the program starts none). The same text <c>lake comparator</c> is given for the
    /// same judgement.
    /// </summary>
    /// <param name="request">The check.</param>
    /// <returns>The configuration's JSON.</returns>
    /// <exception cref="ArgumentNullException">The request is null.</exception>
    public static string Configuration(ProofStatementCheckRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["challenge_module"] = CHALLENGE_MODULE,
            ["solution_module"] = SOLUTION_MODULE,
            ["theorem_names"] = request.Theorems,
            ["permitted_axioms"] = request.Policy.Ordered,
            ["enable_nanoda"] = false
        });
    }

    #endregion

    #region Tools

    /// <summary>The program's environment: that of a Lean process without a search path (it imports nothing), with the toolchain's root.</summary>
    private static IReadOnlyDictionary<string, string> Environment(ProofLeanSetup setup, string folder)
    {
        var variables = new Dictionary<string, string>(ProofLeanEnvironment.For(setup, folder, ""), StringComparer.Ordinal);
        variables.Remove(ProofLeanEnvironment.LEAN_PATH);
        variables[ProofLeanEnvironment.LEAN_SYSROOT] = setup.Root;
        return variables;
    }

    private static ProofStatementCheckResult NotRun(string execution, string message)
    {
        return new ProofStatementCheckResult { Execution = execution, Outcome = ProofResultWords.UNDETERMINED, Message = message };
    }

    #endregion
}
