using OutWit.Controller.AI.Vision.Live.Documents;
using OutWit.Controller.AI.Vision.Live.Expect;
using OutWit.Controller.AI.Vision.Live.Leaks;
using OutWit.Controller.AI.Vision.Model;

namespace OutWit.Controller.AI.Vision.Live.Commands;

/// <summary>
/// <c>check</c>, and the end of <c>preview</c>, <c>dataset</c> and <c>fetch</c>: a run's folder held by
/// <see cref="VisionLiveFolderCheck"/>, summarised by <see cref="VisionLiveSummary"/>, and, with a kit's expectations, held
/// to them (<see cref="VisionLiveExpect"/>). The exit code: 4 on any difference from the kit; else 1 when the documents,
/// the COCO files or the archives do not hold; else 3 when a document or an archive names a machine, or the run raises an
/// alarm the kit does not state; else 0.
/// </summary>
internal sealed class VisionLiveCheck
{
    #region Constants

    /// <summary>The most differences printed.</summary>
    public const int SHOWN_DIFFERENCES = 50;

    #endregion

    #region Fields

    private readonly TextWriter m_output;

    private readonly VisionLiveLeaks m_leaks;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the command.
    /// </summary>
    /// <param name="output">Where the lines go.</param>
    /// <param name="leaks">The rule of what no document or archive may name.</param>
    public VisionLiveCheck(TextWriter output, VisionLiveLeaks leaks)
    {
        m_output = output;
        m_leaks = leaks;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Holds a folder as the command line asks.
    /// </summary>
    /// <param name="arguments">The command line of <c>check</c>.</param>
    /// <returns>The exit code.</returns>
    public int Run(VisionLiveArguments arguments)
    {
        var folder = arguments.Inputs[0];
        if (!Directory.Exists(folder) || !VisionLiveDocuments.Held(folder))
        {
            m_output.WriteLine($"the folder {folder} holds no document of a run");
            return VisionLiveExitCodes.USAGE;
        }

        VisionManifestData? manifest = null;
        string? manifestSha256 = null;
        if (arguments.Manifest != null)
        {
            if (!File.Exists(arguments.Manifest))
            {
                m_output.WriteLine($"the file {arguments.Manifest} is not there");
                return VisionLiveExitCodes.USAGE;
            }

            var reading = VisionManifestReader.Read(File.ReadAllBytes(arguments.Manifest));
            if (reading.Manifest == null)
            {
                m_output.WriteLine($"the manifest {Path.GetFileName(arguments.Manifest)} is refused by the model's reader: {reading.Word}");
                return VisionLiveExitCodes.USAGE;
            }

            manifest = reading.Manifest;
            manifestSha256 = VisionLiveRunFolder.Describe(arguments.Manifest).Sha256;
        }

        string? templateSha256 = null;
        if (arguments.Template != null)
        {
            if (!File.Exists(arguments.Template))
            {
                m_output.WriteLine($"the file {arguments.Template} is not there");
                return VisionLiveExitCodes.USAGE;
            }

            templateSha256 = VisionLiveRunFolder.Describe(arguments.Template).Sha256;
        }

        VisionLiveExpected? expected = null;
        if (arguments.Expected != null)
        {
            string text;
            try
            {
                text = File.ReadAllText(arguments.Expected);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                m_output.WriteLine($"the kit's expectations cannot be read ({exception.GetType().Name})");
                return VisionLiveExitCodes.USAGE;
            }

            expected = VisionLiveExpected.Parse(text, arguments.Run!, out var error);
            if (expected == null)
            {
                m_output.WriteLine($"{Path.GetFileName(arguments.Expected)} is refused: {error}");
                return VisionLiveExitCodes.USAGE;
            }
        }

        m_output.WriteLine($"documents: {folder}");
        return Judge(folder, new VisionLiveCheckInputs(manifest, manifestSha256, templateSha256, arguments.Python, arguments.Sample), expected);
    }

    /// <summary>
    /// Holds a folder, prints its summary and, with a kit's expectations, every difference from them.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="inputs">What the check is given besides the folder.</param>
    /// <param name="expected">A kit's expectations; null when the folder is held to no kit.</param>
    /// <returns>The exit code.</returns>
    public int Judge(string folder, VisionLiveCheckInputs inputs, VisionLiveExpected? expected)
    {
        var (run, verdict) = new VisionLiveFolderCheck(m_output, m_leaks).Check(folder, inputs);
        var alarms = new VisionLiveSummary(m_output).Print(run, verdict);
        var differences = expected != null ? VisionLiveExpect.Compare(run, expected) : [];
        foreach (var difference in differences.Take(SHOWN_DIFFERENCES))
            m_output.WriteLine($"{VisionLiveGuard.LOUD}DIFFERS: {difference}");
        if (differences.Count > SHOWN_DIFFERENCES)
            m_output.WriteLine($"{VisionLiveGuard.LOUD}DIFFERS: and {differences.Count - SHOWN_DIFFERENCES} more");

        if (differences.Count > 0)
        {
            m_output.WriteLine($"{VisionLiveGuard.LOUD}result   : DIFFERS: {differences.Count} difference(s) from the kit's run '{expected!.Run}'");
            return VisionLiveExitCodes.DIFFER;
        }

        if (!verdict.Holds)
        {
            var why = new List<string>();
            if (verdict.Missing.Count > 0)
                why.Add($"{string.Join(", ", verdict.Missing)} not there");
            if (verdict.Invalid.Count > 0)
                why.Add($"{verdict.Invalid.Count} file(s) do not hold to their schemas");
            if (verdict.Violations.Count > 0)
                why.Add($"{verdict.Violations.Count} rule(s) do not hold");
            if (verdict.PythonFailures.Count > 0)
                why.Add($"pycocotools found {verdict.PythonFailures.Count} failure(s)");
            m_output.WriteLine($"{VisionLiveGuard.LOUD}result   : FAILED: {string.Join("; ", why)}");
            return VisionLiveExitCodes.FAILED;
        }

        var loud = new List<string>();
        if (verdict.Leaks.Count > 0)
            loud.Add($"{verdict.Leaks.Count} place(s) name a machine, a node, a path or a time");
        if (expected == null && alarms.Count > 0)
            loud.Add($"the run's alarms: {string.Join(", ", alarms)}");

        if (loud.Count > 0)
        {
            m_output.WriteLine($"{VisionLiveGuard.LOUD}result   : ALARM: {string.Join("; ", loud)}");
            return VisionLiveExitCodes.ALARM;
        }

        m_output.WriteLine(expected == null
            ? "result   : OK: the documents hold to their schemas and to each other, the COCO files and the archives hold, nothing is alarming"
            : $"result   : OK: everything holds, and is as the kit's run '{expected.Run}' expects");
        return VisionLiveExitCodes.OK;
    }

    #endregion
}
