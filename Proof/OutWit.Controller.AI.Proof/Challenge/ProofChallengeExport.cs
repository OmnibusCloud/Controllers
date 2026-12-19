using System.Collections.Concurrent;
using System.Text;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Keys;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Challenge;

/// <summary>
/// The export of a challenge, made once for each challenge key (the model's
/// <see cref="ProofKeys.Challenge"/>, <see cref="Key"/>) and axiom policy, and serving every
/// confirmation of the items of that key under that policy: the challenge elaborated alone
/// (<see cref="ProofChallengeText"/>) by a fresh <c>lean</c> under the profile's budget, writing its
/// compiled module, its text given with the sign of the import's end as an item's is
/// (<see cref="ProofLeanProbe.Signed"/>), and exported by the toolchain's exporter with the constants a solution's export
/// carries (<see cref="ProofCheckExports.Targets"/>: the policy's axioms among them, since the
/// comparator compares every permitted axiom in both exports), then held to the structural
/// pre-check. Two policies are two exports of one challenge, each reused by its own key
/// (<see cref="ProofChallengeRequest.ExportKey"/>). A challenge that gives an error does not
/// elaborate on the profile: it is a <c>challenge_error</c>, with Lean's first error normalised, and
/// there is no export. Each process takes its share of the machine from the admission before it
/// starts. An elaboration or an exporter that the machine ended rather than the challenge (a profile
/// it could not read, an exit or a signal no text gives) is run once more (<see cref="ProofLeanRetry"/>).
/// </summary>
internal static class ProofChallengeExport
{
    #region Constants

    /// <summary>The module a challenge's text is, by its file's name.</summary>
    public const string MODULE = "challenge";

    /// <summary>The file a challenge's text is written to, in its folder.</summary>
    public const string FILE_NAME = MODULE + ".lean";

    private const string JSON = "--json";
    private const string SINGLE_THREAD = "-DElab.async=false";
    private const string OUTPUT = "-o";

    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false);

    #endregion

    #region Functions

    /// <summary>
    /// The challenge key of an item (<see cref="ProofKeys.Challenge"/>): the profile's manifest
    /// digest, the assembler's version (<see cref="ProofLangAssembler.VERSION"/>), the challenge's
    /// text, the item's <c>open</c> entries in order, and the profile's budget of a challenge
    /// (<see cref="ProofLangHeader.CHALLENGE_MAX_HEARTBEATS"/>), never the item's.
    /// </summary>
    /// <param name="profile">The SHA-256 of the profile's manifest.</param>
    /// <param name="challenge">The challenge as the sanitizer accepted it.</param>
    /// <param name="open">The item's <c>open</c> entries as the sanitizer accepted them, in order; null: none.</param>
    /// <returns>The key: 64 lower-case hexadecimal digits.</returns>
    /// <exception cref="ArgumentNullException">The profile or the challenge is null.</exception>
    public static string Key(string profile, ProofLangChallenge challenge, IReadOnlyList<ProofLangOpen>? open = null)
    {
        ArgumentNullException.ThrowIfNull(challenge);

        return ProofKeys.Challenge(profile, ProofLangAssembler.VERSION, challenge.Text, (open ?? []).Select(entry => entry.Text).ToList(),
            ProofLangHeader.CHALLENGE_MAX_HEARTBEATS);
    }

    /// <summary>
    /// Elaborates one challenge alone and exports it with the axioms of its policy.
    /// </summary>
    /// <param name="setup">The toolchain and the profile's search path.</param>
    /// <param name="request">The challenge, its key, its folder, its bounds.</param>
    /// <param name="admission">The admission each process takes its share from; null: the shared one.</param>
    /// <param name="token">Cancels the elaboration and the export.</param>
    /// <returns>Whether it elaborated, and its export.</returns>
    /// <exception cref="ArgumentNullException">The setup or the request is null.</exception>
    /// <exception cref="IOException">The challenge's text could not be written to its folder.</exception>
    public static ProofChallengeResult Run(ProofLeanSetup setup, ProofChallengeRequest request, ProofDegreeAdmission? admission = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(request);

        var text = ProofChallengeText.Assemble(request.Header, request.Challenge, request.Open, out var importLines);
        Directory.CreateDirectory(request.Folder);
        File.WriteAllText(Path.Combine(request.Folder, FILE_NAME), ProofLeanProbe.Signed(text, importLines), UTF8);

        var gate = admission ?? ProofDegreeAdmission.Shared;
        var elaborated = ProofLeanRetry.Run(() =>
        {
            File.Delete(Path.Combine(request.Folder, MODULE + ".olean"));
            return Elaborate(setup, request, importLines, gate, token);
        }, result => ProofLeanRetry.IsEndedByMachine(result.Execution, result.Cause), gate, token);
        if (elaborated.Verdict != ProofCheckVerdict.Accepted)
            return elaborated;

        var export = ProofLeanExport.Run(setup, new ProofLeanExportRequest
        {
            Folder = request.Folder,
            Module = MODULE,
            Targets = ProofCheckExports.Targets(request.Challenge.Name, request.Policy.Set),
            Theorem = request.Challenge.Name,
            MemoryCap = request.MemoryCap
        }, gate, token);

        return new ProofChallengeResult
        {
            Key = request.Key,
            ExportKey = request.ExportKey,
            Verdict = elaborated.Verdict,
            Execution = elaborated.Execution,
            Seconds = elaborated.Seconds,
            Export = export
        };
    }

    /// <summary>
    /// Elaborates and exports every challenge of a set once for its export key: the requests of
    /// one key and one policy after the first are not run again (<see cref="Once"/>). As many run
    /// at once as the degree says, and no more than the admission gives shares for.
    /// </summary>
    /// <param name="setup">The toolchain and the profile's search path.</param>
    /// <param name="requests">The challenges, several of one key and one policy among them.</param>
    /// <param name="degree">How many run at once, at most.</param>
    /// <param name="admission">The admission each process takes its share from; null: the shared one.</param>
    /// <param name="token">Cancels the runs.</param>
    /// <returns>The result of every export key, by the export key (<see cref="ProofChallengeRequest.ExportKey"/>).</returns>
    /// <exception cref="ArgumentNullException">The setup or the requests are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The degree is below 1.</exception>
    public static IReadOnlyDictionary<string, ProofChallengeResult> Set(ProofLeanSetup setup, IEnumerable<ProofChallengeRequest> requests, int degree,
        ProofDegreeAdmission? admission = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentOutOfRangeException.ThrowIfLessThan(degree, 1);

        var results = new ConcurrentDictionary<string, ProofChallengeResult>(StringComparer.Ordinal);
        Parallel.ForEach(Once(requests), new ParallelOptions { MaxDegreeOfParallelism = degree }, request =>
            results[request.ExportKey] = Run(setup, request, admission, token));

        return results;
    }

    /// <summary>
    /// The requests a set runs: the first of each export key, in the set's order. One challenge
    /// under two policies is two exports; under one policy, one.
    /// </summary>
    /// <param name="requests">The challenges.</param>
    /// <returns>The first request of each export key.</returns>
    /// <exception cref="ArgumentNullException">The requests are null.</exception>
    public static IReadOnlyList<ProofChallengeRequest> Once(IEnumerable<ProofChallengeRequest> requests)
    {
        ArgumentNullException.ThrowIfNull(requests);

        return [.. requests.GroupBy(request => request.ExportKey, StringComparer.Ordinal).Select(group => group.First())];
    }

    #endregion

    #region Tools

    /// <summary>The challenge's elaboration alone, its module written: whether it elaborated, by Lean's ending and errors.</summary>
    private static ProofChallengeResult Elaborate(ProofLeanSetup setup, ProofChallengeRequest request, int importLines, ProofDegreeAdmission admission, CancellationToken token)
    {
        using var share = setup.EnterImport(admission, token);
        if (!share.IsAdmitted)
        {
            var refused = ProofLeanRun.NotAdmitted(share);
            return new ProofChallengeResult { Key = request.Key, ExportKey = request.ExportKey, Verdict = refused.Verdict, Execution = refused.Execution, Cause = refused.Cause };
        }

        var output = new ProofLeanOutput(0, ProofCheckRoots.For(setup, request.Folder, request.Folder));
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = setup.Elaborator.Length > 0 ? setup.Elaborator : setup.Lean,
            Arguments = [.. setup.ElaboratorArguments, JSON, SINGLE_THREAD, OUTPUT, MODULE + ".olean", FILE_NAME],
            Folder = request.Folder,
            Environment = ProofLeanEnvironment.For(setup, request.Folder, ""),
            SilenceCap = request.ImportCap,
            WallCap = request.HardCap,
            MemoryCap = request.MemoryCap,
            Watcher = share
        }, output, token);
        if (process.Ending == ProofProcessEnding.Silent)
            setup.Imports?.GiveUp();

        var (verdict, execution, cause) = Classify(process, output, importLines, File.Exists(Path.Combine(request.Folder, MODULE + ".olean")));
        var first = verdict == ProofCheckVerdict.Accepted ? null : output.ErrorMessages.FirstOrDefault();
        return new ProofChallengeResult
        {
            Key = request.Key,
            ExportKey = request.ExportKey,
            Verdict = verdict,
            Execution = execution,
            Cause = cause,
            FirstError = first?.Text ?? "",
            Errors = output.Errors,
            Seconds = process.Seconds
        };
    }

    /// <summary>
    /// The verdict of a challenge's elaboration: a cap, a cancel, a crash, an exit that does not fit
    /// the errors or output that cannot be read leave it without one; an error on an import line, or
    /// an import that passed its cap, means the profile did not load; any other error is a <c>challenge_error</c>; none, with the
    /// module written, is accepted.
    /// </summary>
    private static (ProofCheckVerdict Verdict, ProofCheckExecution Execution, ProofCheckCause Cause) Classify(ProofProcessResult process, ProofLeanOutput output, int importLines, bool written)
    {
        var undetermined = ProofCheckVerdict.Undetermined;
        switch (process.Ending)
        {
            case ProofProcessEnding.NotStarted:
                return (undetermined, ProofCheckExecution.Crashed, ProofCheckCause.NotStarted);
            case ProofProcessEnding.Cancelled:
                return (undetermined, ProofCheckExecution.Cancelled, ProofCheckCause.None);
            case ProofProcessEnding.TimedOut:
                return (undetermined, ProofCheckExecution.Timeout, ProofCheckCause.None);
            case ProofProcessEnding.Silent:
                return (undetermined, ProofCheckExecution.Timeout, ProofCheckCause.ProfileNotLoaded);
            case ProofProcessEnding.MemoryCapped:
                return (undetermined, ProofCheckExecution.MemoryCap, ProofCheckCause.None);
            case ProofProcessEnding.Signaled:
                return (undetermined, ProofCheckExecution.Crashed, ProofCheckCause.Signal);
        }

        if (process.ExitCode is not (0 or 1) || (process.ExitCode == 1) != (output.Errors > 0))
            return (undetermined, ProofCheckExecution.Crashed, ProofCheckCause.ExitUnexpected);

        if (output.Unreadable > 0 || output.OverlongLines > 0 || process.OutputDropped > 0)
            return (undetermined, ProofCheckExecution.Crashed, ProofCheckCause.OutputUnreadable);

        if (output.ErrorMessages.Any(message => message.Line <= importLines))
            return (undetermined, ProofCheckExecution.Crashed, ProofCheckCause.ProfileNotLoaded);

        if (output.Errors > 0)
            return (ProofCheckVerdict.ChallengeError, ProofCheckExecution.Completed, ProofCheckCause.None);

        return written
            ? (ProofCheckVerdict.Accepted, ProofCheckExecution.Completed, ProofCheckCause.None)
            : (undetermined, ProofCheckExecution.Crashed, ProofCheckCause.ExitUnexpected);
    }

    #endregion
}
