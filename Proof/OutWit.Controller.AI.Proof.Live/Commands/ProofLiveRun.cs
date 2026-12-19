using System.Globalization;
using OutWit.Controller.AI.Proof.Live.Documents;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Live.Server;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Live.Commands;

/// <summary>
/// <c>run</c>, <c>replay</c> and <c>fetch</c>: a run of <c>ProofRun</c> or of <c>ProofReplay</c>
/// submitted (its inputs uploaded first) or taken by its job's id, waited for with its progress,
/// its four documents downloaded into a folder before anything else is done, and held by
/// <see cref="ProofLiveFolderCheck"/> (each to its schema, the four to each other, every value to
/// the rule that names no machine); then the summary. Options out of their ranges and a folder
/// that cannot take the documents are refused before anything is sent. Whatever stops the tool
/// after the submit says that the job goes on on the server, and how to fetch its documents.
/// </summary>
internal sealed class ProofLiveRun
{
    #region Constants

    /// <summary>The script of a check run.</summary>
    public const string RUN_SCRIPT = "ProofRun";

    /// <summary>The script of a replay.</summary>
    public const string REPLAY_SCRIPT = "ProofReplay";

    private const string FETCH_PREFIX = "proof-fetch-";
    private const int FOLDER_ID_CHARACTERS = 12;
    private const string ON_SERVER = "where the machines do the work";

    #endregion

    #region Fields

    private readonly ProofLiveSession m_session;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the command.
    /// </summary>
    /// <param name="session">The server, the output and the rule.</param>
    public ProofLiveRun(ProofLiveSession session)
    {
        m_session = session;
    }

    #endregion

    #region Functions

    /// <summary>The folder a run's documents go to when none is named: the prefix and the time now.</summary>
    /// <param name="prefix"><c>proof-run-</c> or <c>proof-replay-</c>.</param>
    /// <returns>The folder, in the current folder.</returns>
    public static string DefaultFolder(string prefix)
    {
        return prefix + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
    }

    /// <summary>The folder a fetched run's documents go to when none is named: <c>proof-fetch-</c> and the head of the job's id.</summary>
    /// <param name="id">The job.</param>
    /// <returns>The folder, in the current folder.</returns>
    public static string FetchFolder(Guid id)
    {
        return FETCH_PREFIX + id.ToString("N")[..FOLDER_ID_CHARACTERS];
    }

    /// <summary>
    /// Runs an item set.
    /// </summary>
    /// <param name="items">The item set.</param>
    /// <param name="options">The run's options as given.</param>
    /// <param name="folder">Where the documents go.</param>
    /// <param name="ct">Stops the tool's part; a submitted job goes on on the server.</param>
    /// <returns>The exit code.</returns>
    public async Task<int> RunAsync(string items, ProofCheckOptionsData options, string folder, CancellationToken ct)
    {
        Output.WriteLine($"options  : {ProofLiveOptions.Describe(options)}");
        if (Refuse(ProofCheckOptionsRules.Check(options), folder) is { } refused)
            return refused;

        try
        {
            IProofLiveJob job;
            try
            {
                var blob = await ProofLiveInput.UploadAsync(m_session, "items", items, ct);
                job = await Submit(RUN_SCRIPT, [blob, options], ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                Output.WriteLine($"{ProofLiveGuard.LOUD}stopped (Ctrl+C) before the run was submitted: no job of it runs on the server");
                return ProofLiveExitCodes.STOPPED;
            }

            return await FinishAsync(job, ProofLiveDocuments.RUN, folder, ct);
        }
        finally
        {
            ProofLiveFolder.RemoveIfEmpty(folder);
        }
    }

    /// <summary>
    /// Replays a submission.
    /// </summary>
    /// <param name="manifest">The manifest.</param>
    /// <param name="challenge">The challenge.</param>
    /// <param name="project">The project: an export or the compiled files.</param>
    /// <param name="options">The replay's options as given.</param>
    /// <param name="folder">Where the documents go.</param>
    /// <param name="ct">Stops the tool's part; a submitted job goes on on the server.</param>
    /// <returns>The exit code.</returns>
    public async Task<int> ReplayAsync(string manifest, string challenge, string project, ProofReplayOptionsData options, string folder, CancellationToken ct)
    {
        Output.WriteLine($"options  : {ProofLiveOptions.Describe(options)}");
        if (Refuse(ProofReplayOptionsRules.Check(options), folder) is { } refused)
            return refused;

        try
        {
            IProofLiveJob job;
            try
            {
                var blobs = await ProofLiveReplayInputs.UploadAsync(m_session, manifest, challenge, project, ct);
                job = await Submit(REPLAY_SCRIPT, [blobs.Manifest, blobs.Challenge, blobs.Project, options], ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                Output.WriteLine($"{ProofLiveGuard.LOUD}stopped (Ctrl+C) before the replay was submitted: no job of it runs on the server");
                return ProofLiveExitCodes.STOPPED;
            }

            return await FinishAsync(job, ProofLiveDocuments.REPLAY, folder, ct);
        }
        finally
        {
            ProofLiveFolder.RemoveIfEmpty(folder);
        }
    }

    /// <summary>
    /// Fetches the documents of a run or a replay submitted earlier, by its job.
    /// </summary>
    /// <param name="id">The job.</param>
    /// <param name="folder">Where the documents go.</param>
    /// <param name="ct">Stops the waiting and the downloads; the job goes on on the server.</param>
    /// <returns>The exit code; 2 when the job runs another script.</returns>
    public async Task<int> FetchAsync(Guid id, string folder, CancellationToken ct)
    {
        if (!ProofLiveFolder.Prepare(folder, out var unusable))
        {
            Output.WriteLine($"{unusable}; nothing was fetched");
            return ProofLiveExitCodes.USAGE;
        }

        try
        {
            m_session.Leaks.Allow(id);
            IProofLiveJob job;
            try
            {
                job = await m_session.Server.OpenAsync(id, ct);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Output.WriteLine($"{ProofLiveGuard.LOUD}the job {id} cannot be read ({exception.GetType().Name}): {exception.Message}");
                return ProofLiveExitCodes.ERROR;
            }

            var documents = job.Script switch
            {
                RUN_SCRIPT => ProofLiveDocuments.RUN,
                REPLAY_SCRIPT => ProofLiveDocuments.REPLAY,
                _ => null
            };
            if (documents == null)
            {
                Output.WriteLine($"the job {id} runs {job.Script}, not {RUN_SCRIPT} or {REPLAY_SCRIPT}: fetch takes the job of a run or a replay; nothing was fetched");
                return ProofLiveExitCodes.USAGE;
            }

            Output.WriteLine($"{job.Script} fetched: job {job.Id}");
            return await FinishAsync(job, documents, folder, ct);
        }
        finally
        {
            ProofLiveFolder.RemoveIfEmpty(folder);
        }
    }

    #endregion

    #region Tools

    /// <summary>Refuses what a run cannot be given before anything is sent: options out of their ranges, a folder that cannot take the documents.</summary>
    private int? Refuse(IReadOnlyList<string> problems, string folder)
    {
        if (problems.Count > 0)
        {
            Output.WriteLine("the options are out of range; nothing was sent:");
            foreach (var problem in problems)
                Output.WriteLine($"  {problem}");

            return ProofLiveExitCodes.USAGE;
        }

        if (ProofLiveFolder.Prepare(folder, out var unusable))
            return null;

        Output.WriteLine($"{unusable}; nothing was sent");
        return ProofLiveExitCodes.USAGE;
    }

    private async Task<IProofLiveJob> Submit(string script, IReadOnlyList<object?> parameters, CancellationToken ct)
    {
        var job = await m_session.Server.SubmitAsync(script, parameters, ct);
        m_session.Leaks.Allow(job.Id);
        Output.WriteLine($"{script} submitted: job {job.Id}");
        return job;
    }

    /// <summary>Waits for a job, downloads its four documents before anything else, holds them and prints the summary.</summary>
    private async Task<int> FinishAsync(IProofLiveJob job, IReadOnlyList<ProofLiveDocument> documents, string folder, CancellationToken ct)
    {
        var waited = await ProofLiveWait.WaitAsync(m_session, job, ON_SERVER, ct);
        if (waited != ProofLiveExitCodes.OK)
        {
            if (waited is ProofLiveExitCodes.STOPPED or ProofLiveExitCodes.ERROR)
                Fetch(job, folder);

            return waited;
        }

        Output.WriteLine($"documents: {folder}");
        var missing = new List<string>();
        var undownloaded = new List<string>();
        foreach (var document in documents)
        {
            try
            {
                var blob = await job.ResultAsync<Guid?>(document.Variable, ct);
                if (blob == null)
                {
                    Output.WriteLine($"{ProofLiveGuard.LOUD}{document.File,-16} DID NOT COME (the job's variable {document.Variable} names no blob)");
                    missing.Add(document.File);
                    continue;
                }

                m_session.Leaks.Allow(blob.Value);
                await m_session.Server.DownloadAsync(blob.Value, Path.Combine(folder, document.File), new ProofLiveProgress(Output, "download"), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                Output.WriteLine($"{ProofLiveGuard.LOUD}stopped (Ctrl+C) while the documents were downloaded");
                Fetch(job, folder);
                return ProofLiveExitCodes.STOPPED;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Output.WriteLine($"{ProofLiveGuard.LOUD}{document.File,-16} COULD NOT BE DOWNLOADED ({exception.GetType().Name}): {exception.Message}");
                undownloaded.Add(document.File);
            }
        }

        if (undownloaded.Count > 0)
        {
            Fetch(job, folder);
            return ProofLiveExitCodes.ERROR;
        }

        if (missing.Count > 0)
        {
            Output.WriteLine($"{ProofLiveGuard.LOUD}result   : FAILED: {string.Join(", ", missing)} did not come");
            return ProofLiveExitCodes.FAILED;
        }

        return Judge(folder, documents, Output, m_session.Leaks);
    }

    /// <summary>
    /// Holds the documents in a folder and prints the summary: the end of <c>run</c>, <c>replay</c>
    /// and <c>fetch</c>, and the first half of <c>expect</c>.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="documents">The set it holds.</param>
    /// <param name="output">Where the lines go.</param>
    /// <param name="leaks">The rule of what no document may name.</param>
    /// <returns>0 when everything holds and nothing is alarming; 3 when something is; 1 when a document is missing, does not hold or does not agree.</returns>
    public static int Judge(string folder, IReadOnlyList<ProofLiveDocument> documents, TextWriter output, ProofLiveLeaks leaks)
    {
        var verdict = new ProofLiveFolderCheck(output, leaks).Check(folder, documents);
        if (verdict.Missing.Count > 0)
        {
            output.WriteLine($"{ProofLiveGuard.LOUD}result   : FAILED: {string.Join(", ", verdict.Missing)} {(verdict.Missing.Count == 1 ? "is" : "are")} not there");
            return ProofLiveExitCodes.FAILED;
        }

        var alarms = verdict.IsReplay ? new ProofLiveReplaySummary(output).Print(folder) : new ProofLiveCheckSummary(output).Print(folder);
        if (!verdict.Holds)
        {
            var why = new List<string>();
            if (verdict.Invalid.Count > 0)
                why.Add($"{string.Join(", ", verdict.Invalid)} {(verdict.Invalid.Count == 1 ? "does" : "do")} not hold to {(verdict.Invalid.Count == 1 ? "its schema" : "their schemas")}");

            if (verdict.Violations.Count > 0)
                why.Add($"the documents do not agree ({verdict.Violations.Count} violation(s))");

            output.WriteLine($"{ProofLiveGuard.LOUD}result   : FAILED: {string.Join("; ", why)}");
            return ProofLiveExitCodes.FAILED;
        }

        var loud = alarms.ToList();
        if (verdict.Leaks.Count > 0)
            loud.Add($"{verdict.Leaks.Count} place(s) name a machine, a node or a path");

        if (loud.Count > 0)
        {
            output.WriteLine($"{ProofLiveGuard.LOUD}result   : ALARM: {string.Join("; ", loud)}");
            return ProofLiveExitCodes.ALARM;
        }

        output.WriteLine("result   : OK: the four documents hold to their schemas and to each other, nothing is alarming");
        return ProofLiveExitCodes.OK;
    }

    /// <summary>Says that the job goes on on the server, and how to fetch its documents.</summary>
    private void Fetch(IProofLiveJob job, string folder)
    {
        var target = ProofLiveFolder.HoldsDocuments(folder) ? FetchFolder(job.Id) : folder;
        Output.WriteLine($"{ProofLiveGuard.LOUD}the job {job.Id} goes on on the server; its documents, once it has ended: proof-live fetch {job.Id} --out {target}");
    }

    #endregion

    #region Properties

    private TextWriter Output => m_session.Output;

    #endregion
}
