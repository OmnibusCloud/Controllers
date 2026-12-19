using System.Text.Json;
using OutWit.Controller.AI.Vision.Live.Documents;
using OutWit.Controller.AI.Vision.Live.Leaks;
using OutWit.Controller.AI.Vision.Live.Server;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Live.Commands;

/// <summary>
/// <c>preview</c>, <c>dataset</c> and <c>fetch</c>: a run of <c>VisionPreview</c> or <c>VisionDataset</c> submitted (the
/// template and the manifest uploaded first) or taken by its job's id, waited for with its progress, everything it made
/// fetched by blob into a folder (<see cref="VisionLiveDownload"/>) before anything else is done, and held as <c>check</c>
/// holds a folder. Options out of the controller's ranges, a manifest its reader refuses, and a folder that cannot take
/// the products are refused before anything is sent. Whatever stops the tool after the submit says that the job goes on
/// on the server, and how to fetch what it makes.
/// </summary>
internal sealed class VisionLiveRun
{
    #region Constants

    /// <summary>The script of a preview.</summary>
    public const string PREVIEW_SCRIPT = "VisionPreview";

    /// <summary>The script of a dataset.</summary>
    public const string DATASET_SCRIPT = "VisionDataset";

    private const string ON_SERVER = "where the machines do the work";

    private static readonly JsonSerializerOptions JSON = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    #endregion

    #region Fields

    private readonly VisionLiveSession m_session;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the command.
    /// </summary>
    /// <param name="session">The server, the output and the rule.</param>
    public VisionLiveRun(VisionLiveSession session)
    {
        m_session = session;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Runs a kit.
    /// </summary>
    /// <param name="script"><see cref="PREVIEW_SCRIPT"/> or <see cref="DATASET_SCRIPT"/>.</param>
    /// <param name="template">The template (.blend).</param>
    /// <param name="manifest">The manifest.</param>
    /// <param name="options">The run's options as given.</param>
    /// <param name="folder">Where the products go.</param>
    /// <param name="arguments">The command line: the images, the sample, the Python.</param>
    /// <param name="ct">Stops the tool's part; a submitted job goes on on the server.</param>
    /// <returns>The exit code.</returns>
    public async Task<int> RunAsync(string script, string template, string manifest, VisionOptionsData options, string folder, VisionLiveArguments arguments, CancellationToken ct)
    {
        Output.WriteLine($"options  : {VisionLiveRunOptions.Describe(options)}");
        var held = script == PREVIEW_SCRIPT ? VisionOptionsRules.Preview(options) : options;
        var problems = VisionOptionsRules.Check(held);
        if (problems.Count > 0)
        {
            Output.WriteLine("the options are out of the controller's ranges; nothing was sent:");
            foreach (var problem in problems)
                Output.WriteLine($"  {problem.Code}: {problem.Detail}");
            return VisionLiveExitCodes.USAGE;
        }

        var reading = VisionManifestReader.Read(File.ReadAllBytes(manifest));
        if (reading.Manifest == null)
        {
            Output.WriteLine($"the manifest {Path.GetFileName(manifest)} is refused by the model's reader ({reading.Word}); nothing was sent");
            return VisionLiveExitCodes.USAGE;
        }

        try
        {
            IVisionLiveJob job;
            (long Bytes, string Sha256) templateFile, manifestFile;
            try
            {
                templateFile = await VisionLiveInput.DescribeAsync(template, ct);
                manifestFile = await VisionLiveInput.DescribeAsync(manifest, ct);
                var scene = await VisionLiveInput.UploadAsync(m_session, "template", template, ct);
                var manifestBlob = await VisionLiveInput.UploadAsync(m_session, "manifest", manifest, ct);
                job = await m_session.Server.SubmitAsync(script, [new RenderSceneRefData { BlendBlobId = scene }, manifestBlob, options], ct);
                m_session.Leaks.Allow(job.Id);
                Output.WriteLine($"{script} submitted: job {job.Id}");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                Output.WriteLine($"{VisionLiveGuard.LOUD}stopped (Ctrl+C) before the run was submitted: no job of it runs on the server");
                return VisionLiveExitCodes.STOPPED;
            }

            var record = new Dictionary<string, object?>
            {
                ["schema"] = "vision-live-run/1",
                ["script"] = script,
                ["job"] = job.Id,
                ["options"] = options,
                ["template"] = new Dictionary<string, object> { ["file"] = Path.GetFileName(template), ["bytes"] = templateFile.Bytes, ["sha256"] = templateFile.Sha256 },
                ["manifest"] = new Dictionary<string, object> { ["file"] = Path.GetFileName(manifest), ["bytes"] = manifestFile.Bytes, ["sha256"] = manifestFile.Sha256 },
                ["images"] = arguments.Images.ToString().ToLowerInvariant()
            };
            return await FinishAsync(job, folder, record, new VisionLiveCheckInputs(reading.Manifest, manifestFile.Sha256, templateFile.Sha256, arguments.Python, arguments.Sample),
                arguments, ct);
        }
        finally
        {
            VisionLiveFolder.RemoveIfEmpty(folder);
        }
    }

    /// <summary>
    /// Fetches what a preview or a dataset submitted earlier made, by its job.
    /// </summary>
    /// <param name="id">The job.</param>
    /// <param name="folder">Where the products go.</param>
    /// <param name="arguments">The command line: the images, the sample, the Python.</param>
    /// <param name="ct">Stops the waiting and the downloads; the job goes on on the server.</param>
    /// <returns>The exit code; 2 when the job runs another script.</returns>
    public async Task<int> FetchAsync(Guid id, string folder, VisionLiveArguments arguments, CancellationToken ct)
    {
        try
        {
            m_session.Leaks.Allow(id);
            IVisionLiveJob job;
            try
            {
                job = await m_session.Server.OpenAsync(id, ct);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Output.WriteLine($"{VisionLiveGuard.LOUD}the job {id} cannot be read ({exception.GetType().Name}): {exception.Message}");
                return VisionLiveExitCodes.ERROR;
            }

            if (job.Script is not (PREVIEW_SCRIPT or DATASET_SCRIPT))
            {
                Output.WriteLine($"the job {id} runs {job.Script}, not {PREVIEW_SCRIPT} or {DATASET_SCRIPT}: fetch takes the job of a preview or a dataset; nothing was fetched");
                return VisionLiveExitCodes.USAGE;
            }

            Output.WriteLine($"{job.Script} fetched: job {job.Id}");
            var record = new Dictionary<string, object?>
            {
                ["schema"] = "vision-live-run/1",
                ["script"] = job.Script,
                ["job"] = job.Id,
                ["images"] = arguments.Images.ToString().ToLowerInvariant()
            };
            return await FinishAsync(job, folder, record, new VisionLiveCheckInputs(null, null, null, arguments.Python, arguments.Sample), arguments, ct);
        }
        finally
        {
            VisionLiveFolder.RemoveIfEmpty(folder);
        }
    }

    #endregion

    #region Tools

    /// <summary>Waits for a job, fetches what it made before anything else, writes run.json, holds the folder and prints the summary.</summary>
    private async Task<int> FinishAsync(IVisionLiveJob job, string folder, Dictionary<string, object?> record, VisionLiveCheckInputs inputs, VisionLiveArguments arguments,
        CancellationToken ct)
    {
        var waited = await VisionLiveWait.WaitAsync(m_session, job, ON_SERVER, ct);
        if (waited != VisionLiveExitCodes.OK)
        {
            if (waited is VisionLiveExitCodes.STOPPED or VisionLiveExitCodes.ERROR)
                Fetch(job, folder);

            return waited;
        }

        Output.WriteLine($"products : {folder}");
        (int Files, long Bytes)? fetched;
        try
        {
            fetched = await new VisionLiveDownload(m_session).FetchAsync(job, folder, arguments.Images, arguments.Sample, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            Output.WriteLine($"{VisionLiveGuard.LOUD}stopped (Ctrl+C) while the products were fetched");
            Fetch(job, folder);
            return VisionLiveExitCodes.STOPPED;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Output.WriteLine($"{VisionLiveGuard.LOUD}a product COULD NOT BE FETCHED ({exception.GetType().Name}): {exception.Message}");
            Fetch(job, folder);
            return VisionLiveExitCodes.ERROR;
        }

        if (fetched == null)
        {
            Output.WriteLine($"{VisionLiveGuard.LOUD}result   : FAILED: the run did not hand out what it makes");
            return VisionLiveExitCodes.FAILED;
        }

        record["fetched"] = new Dictionary<string, object> { ["files"] = fetched.Value.Files, ["bytes"] = fetched.Value.Bytes };
        File.WriteAllText(Path.Combine(folder, VisionLiveDocuments.RUN_FILE), JsonSerializer.Serialize(record, JSON));
        return new VisionLiveCheck(Output, m_session.Leaks).Judge(folder, inputs, null);
    }

    /// <summary>Says that the job goes on on the server, and how to fetch what it makes.</summary>
    private void Fetch(IVisionLiveJob job, string folder)
    {
        var target = VisionLiveDocuments.Held(folder) ? VisionLiveFolder.FetchFolder(job.Id) : folder;
        Output.WriteLine($"{VisionLiveGuard.LOUD}the job {job.Id} goes on on the server; what it makes, once it has ended: vision-live fetch {job.Id} --out {target}");
    }

    #endregion

    #region Properties

    private TextWriter Output => m_session.Output;

    #endregion
}
