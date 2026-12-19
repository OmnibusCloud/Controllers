using System.Globalization;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Live.Server;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Live.Commands;

/// <summary>
/// <c>prepare</c>: runs <c>ProofPrepareProfile</c>, which makes the profile ready on the machines
/// that accepted Proof, and prints one line for each answer: what is held, what was fetched, the
/// seconds, the degree and its reason, and the fault when there is one. The answers come as the
/// platform kept them, anonymous by design: a line names no machine, and the answers are counted by
/// what they say.
/// </summary>
internal sealed class ProofLivePrepare
{
    #region Constants

    /// <summary>The script.</summary>
    public const string SCRIPT = "ProofPrepareProfile";

    private const string RESULT = "result";
    private const double BYTES_PER_MIB = 1024.0 * 1024.0;

    #endregion

    #region Fields

    private readonly ProofLiveSession m_session;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the command.
    /// </summary>
    /// <param name="session">The server, the output and the rule.</param>
    public ProofLivePrepare(ProofLiveSession session)
    {
        m_session = session;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Prepares the profile.
    /// </summary>
    /// <param name="profile">The profile's id; empty for the controller's own.</param>
    /// <param name="ct">Stops the local waiting.</param>
    /// <returns>The exit code: 0 when every answer holds the profile or the toolchain; 1 when one holds neither, or none came.</returns>
    public async Task<int> RunAsync(string profile, CancellationToken ct)
    {
        Output.WriteLine($"profile  : {(profile.Length == 0 ? "the controller's own" : profile)}");
        var (job, exit) = await ProofLiveWait.SubmitAsync(m_session, SCRIPT, [profile], "where the machines it planned make the profile ready", ct);
        if (job == null)
            return exit;

        var answers = await AnswersAsync(job, ct);
        if (answers == null || answers.Count == 0)
        {
            Output.WriteLine($"{ProofLiveGuard.LOUD}no answer came back: the server planned no machine that accepted Proof");
            return ProofLiveExitCodes.FAILED;
        }

        return Print(answers);
    }

    /// <summary>
    /// Prints the answers, one line each and the totals.
    /// </summary>
    /// <param name="answers">The answers as the platform kept them; an answer that is null is a machine that gave none.</param>
    /// <returns>The exit code: 0 when every answer holds the profile or the toolchain.</returns>
    public int Print(IReadOnlyList<ProofPreparationData?> answers)
    {
        var number = 0;
        foreach (var answer in answers)
        {
            number++;
            if (answer == null)
            {
                Output.WriteLine($"{ProofLiveGuard.LOUD}answer {number,3} of {answers.Count}: none");
                continue;
            }

            var held = answer.Prepared.Length == 0 ? "none" : answer.Prepared;
            var fault = answer.FaultCode.Length == 0 ? "" : $"; fault {answer.FaultCode}: {answer.FaultMessage}";
            var steps = answer.Steps.Count == 0 ? "everything was held" : string.Join(", ", answer.Steps.Select(step => $"{step.Part} {step.Stage} {Seconds(step.Seconds)} s"));
            var loud = answer.FaultCode.Length > 0 || held == "none";
            Output.WriteLine($"{(loud ? ProofLiveGuard.LOUD : "  ")}answer {number,3} of {answers.Count}: {held} {answer.ProfileId}, fetched {answer.FetchedBytes / BYTES_PER_MIB:F1} MiB " +
                             $"in {Seconds(answer.Seconds)} s; degree {answer.CheckDegree} ({answer.DegreeReason}); {steps}{fault}");
        }

        var states = answers.GroupBy(answer => answer == null ? "no answer" : answer.Prepared.Length == 0 ? "none" : answer.Prepared)
            .Select(group => $"{group.Key} {group.Count()}");
        var faults = answers.Where(answer => answer is { FaultCode.Length: > 0 }).GroupBy(answer => answer!.FaultCode).Select(group => $"{group.Key} {group.Count()}").ToList();
        Output.WriteLine($"answers  : {answers.Count}: {string.Join(", ", states)}{(faults.Count > 0 ? $"; faults {string.Join(", ", faults)}" : "")}");

        var ready = answers.All(answer => answer != null && answer.FaultCode.Length == 0
                                                          && answer.Prepared is ProofPreparationData.PROFILE or ProofPreparationData.TOOLCHAIN);
        return ready ? ProofLiveExitCodes.OK : ProofLiveExitCodes.FAILED;
    }

    #endregion

    #region Tools

    /// <summary>
    /// The job's collection of answers. The server hands a variable out as the type it holds: Grid fills a
    /// collection as a list, and the tool asks for the other shape a collection can have when that one is not it.
    /// When neither can be read, the second failure is the one said.
    /// </summary>
    private static async Task<List<ProofPreparationData?>?> AnswersAsync(IProofLiveJob job, CancellationToken ct)
    {
        try
        {
            if (await job.ResultAsync<List<ProofPreparationData?>>(RESULT, ct) is { } list)
                return list;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // the other shape is asked for below; its failure, if any, is the one said
        }

        return (await job.ResultAsync<ProofPreparationData?[]>(RESULT, ct))?.ToList();
    }

    private static string Seconds(double seconds)
    {
        return seconds.ToString("0.#", CultureInfo.InvariantCulture);
    }

    #endregion

    #region Properties

    private TextWriter Output => m_session.Output;

    #endregion
}
