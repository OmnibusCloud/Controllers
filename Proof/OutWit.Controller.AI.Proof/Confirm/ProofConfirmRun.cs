using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Confirm;

/// <summary>
/// One confirmation: a candidate's export judged against its challenge's export under one axiom
/// policy by the toolchain's comparator, <c>lake comparator --challenge-from-export
/// --solution-from-export</c>. Its configuration names the theorem and the policy's axioms, and no
/// kernel but Lean's own (<c>enable_nanoda</c> false); its own sandbox is off (on a trusted machine
/// it would wrap only the kernel, and nothing of the candidate runs: it reads two data files). The
/// inputs are held to their records first (<see cref="ProofConfirmInputs"/>): a difference refuses
/// them and the comparator does not run. It then takes its share of the machine from the admission (its
/// own size, <see cref="ProofConfirmRequest.Share"/>: it holds two exports and no profile),
/// runs under the caps on its whole process tree with a cleared environment, and its ending is read
/// by the pinned table (<see cref="ProofConfirmEndings"/>), its message normalised.
/// </summary>
internal static class ProofConfirmRun
{
    #region Constants

    /// <summary>The comparator's configuration, in the confirmation's folder.</summary>
    public const string CONFIG = "comparator.json";

    private const string COMPARATOR = "comparator";
    private const string CONFIG_OPTION = "--config";
    private const string CHALLENGE_OPTION = "--challenge-from-export";
    private const string SOLUTION_OPTION = "--solution-from-export";
    private const string NO_SANDBOX_OPTION = "--inadvisably-no-sandbox";

    // The configuration names modules even when both exports are given (it then builds none).
    private const string CHALLENGE_MODULE = "Challenge";
    private const string SOLUTION_MODULE = "Solution";

    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false);

    #endregion

    #region Functions

    /// <summary>
    /// Confirms one candidate's export.
    /// </summary>
    /// <param name="setup">The toolchain, and the folders of the programs the comparator asks for.</param>
    /// <param name="request">The exports, the theorem, the policy, the folder, the caps.</param>
    /// <param name="admission">The admission the comparator takes its share from; null: the shared one.</param>
    /// <param name="token">Cancels the reading of the inputs, the wait for a share and the run.</param>
    /// <returns>The outcome and the execution, or the refusal of the input.</returns>
    /// <exception cref="ArgumentNullException">The setup or the request is null.</exception>
    /// <exception cref="IOException">The comparator's configuration could not be written to the folder.</exception>
    public static ProofConfirmResult Run(ProofLeanSetup setup, ProofConfirmRequest request, ProofDegreeAdmission? admission = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(request);

        var roots = ProofCheckRoots.For(setup, request.Folder, request.Folder);
        (string Code, string Reason, string SolutionSha256, string ChallengeSha256) inputs;
        try
        {
            token.ThrowIfCancellationRequested();
            inputs = ProofConfirmInputs.Check(request, token);
        }
        catch (OperationCanceledException)
        {
            return NotRun(request, ProofResultWords.CANCELLED, "", "", roots);
        }

        if (inputs.Code.Length > 0)
            return NotRun(request, ProofResultWords.NONE, inputs.Code, inputs.Reason, roots, inputs.SolutionSha256, inputs.ChallengeSha256);

        using var share = (admission ?? ProofDegreeAdmission.Shared).Enter(request.Share, token);
        if (!share.IsAdmitted)
        {
            return share.Outcome == ProofDegreeShareOutcome.Cancelled
                ? NotRun(request, ProofResultWords.CANCELLED, "", "", roots, inputs.SolutionSha256, inputs.ChallengeSha256)
                : NotRun(request, ProofResultWords.NONE, ProofResultWords.MEMORY_INSUFFICIENT, "the machine cannot hold the comparator: " + share.Reason, roots,
                    inputs.SolutionSha256, inputs.ChallengeSha256);
        }

        var (process, output) = Judge(setup, request, token: token);
        var (execution, outcome, message) = ProofConfirmEndings.Classify(process, output.Lines, output.Unreadable);
        return new ProofConfirmResult
        {
            Key = request.Key,
            Outcome = outcome,
            Execution = execution,
            Message = ProofCheckMessages.Normalise(message, roots),
            ExitCode = process.ExitCode,
            Signal = process.Signal,
            SolutionSha256 = inputs.SolutionSha256,
            ChallengeSha256 = inputs.ChallengeSha256,
            Seconds = process.Seconds,
            PeakMemory = process.PeakMemory
        };
    }

    /// <summary>
    /// Runs the comparator on the request's two exports, as they are: no record is checked and no
    /// share is taken. What a confirmation runs once its inputs were taken, and what a test of the
    /// comparator's own endings runs on inputs made wrong on purpose.
    /// </summary>
    /// <param name="setup">The toolchain, and the folders of the programs the comparator asks for.</param>
    /// <param name="request">The exports, the theorem, the policy, the folder, the caps.</param>
    /// <param name="configuration">The comparator's configuration; null: the request's (<see cref="Configuration"/>), which is what a confirmation runs with.</param>
    /// <param name="token">Cancels the run.</param>
    /// <returns>How the process ended, and what it printed on its standard output.</returns>
    /// <exception cref="ArgumentNullException">The setup or the request is null.</exception>
    /// <exception cref="IOException">The comparator's configuration could not be written to the folder.</exception>
    public static (ProofProcessResult Process, ProofConfirmOutput Output) Judge(ProofLeanSetup setup, ProofConfirmRequest request, string? configuration = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(request);

        Directory.CreateDirectory(request.Folder);
        var config = Path.Combine(request.Folder, CONFIG);
        File.WriteAllText(config, configuration ?? Configuration(request), UTF8);

        var output = new ProofConfirmOutput();
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = setup.Comparator.Length > 0 ? setup.Comparator : setup.Lake,
            Arguments =
            [
                .. setup.ComparatorArguments, COMPARATOR, CONFIG_OPTION, config, CHALLENGE_OPTION, Path.GetFullPath(request.Challenge.Path),
                SOLUTION_OPTION, Path.GetFullPath(request.Solution.Path), NO_SANDBOX_OPTION
            ],
            Folder = request.Folder,
            Environment = ProofLeanEnvironment.ForComparator(setup, request.Folder),
            WallCap = request.WallCap,
            MemoryCap = request.MemoryCap
        }, output, token);

        return (process, output);
    }

    /// <summary>
    /// The comparator's configuration: the theorem, the policy's axioms in the order an export's
    /// targets name them, no kernel but Lean's own. The modules are named because the format wants
    /// them; with both exports given nothing is built.
    /// </summary>
    /// <param name="request">The confirmation.</param>
    /// <returns>The configuration, as JSON.</returns>
    public static string Configuration(ProofConfirmRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["challenge_module"] = CHALLENGE_MODULE,
            ["solution_module"] = SOLUTION_MODULE,
            ["theorem_names"] = new[] { request.Theorem },
            ["permitted_axioms"] = request.Policy.Ordered,
            ["enable_nanoda"] = false
        });
    }

    #endregion

    #region Tools

    /// <summary>A confirmation whose comparator did not run: its input refused, no share for it, or a cancel.</summary>
    private static ProofConfirmResult NotRun(ProofConfirmRequest request, string execution, string refusal, string reason, ProofCheckRoots roots,
        string solutionSha256 = "", string challengeSha256 = "")
    {
        return new ProofConfirmResult
        {
            Key = request.Key,
            Outcome = ProofResultWords.UNDETERMINED,
            Execution = execution,
            Refusal = refusal,
            Message = ProofCheckMessages.Normalise(reason, roots),
            SolutionSha256 = solutionSha256,
            ChallengeSha256 = challengeSha256
        };
    }

    #endregion
}
