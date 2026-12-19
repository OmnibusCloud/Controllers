using OutWit.Controller.AI.Vision.Live.Documents;
using OutWit.Controller.AI.Vision.Live.Leaks;

namespace OutWit.Controller.AI.Vision.Live.Commands;

/// <summary>
/// <c>leaks</c>: the controller's anonymity criterion held on a run's folder, alone: no document (the five and every
/// shard's COCO file, <c>samples.jsonl</c> line by line), no archive entry and no PNG chunk holds a path, a machine's or a
/// user's name, a node's id or a time of a machine. The names come from the file the command line names, one a line,
/// never from the tool. Every finding is printed with its file and place, never the value. Exit 3 on any finding, 0 on
/// none.
/// </summary>
internal sealed class VisionLiveLeaksCommand
{
    #region Fields

    private readonly TextWriter m_output;

    private readonly VisionLiveLeaks m_leaks;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the command.
    /// </summary>
    /// <param name="output">Where the lines go.</param>
    /// <param name="leaks">The rule, with the names of the file.</param>
    public VisionLiveLeaksCommand(TextWriter output, VisionLiveLeaks leaks)
    {
        m_output = output;
        m_leaks = leaks;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Scans a folder.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The exit code.</returns>
    public int Run(string folder)
    {
        if (!Directory.Exists(folder) || !VisionLiveDocuments.Held(folder))
        {
            m_output.WriteLine($"the folder {folder} holds no document of a run");
            return VisionLiveExitCodes.USAGE;
        }

        m_output.WriteLine($"leaks    : {folder}, {m_leaks.Names} name(s) looked for, besides any path, node id and time");
        var findings = new List<string>();
        int documents = 0, archives = 0;
        foreach (var document in VisionLiveDocuments.ALL)
        {
            var path = Path.Combine(folder, document.File);
            if (!File.Exists(path))
                continue;

            documents++;
            findings.AddRange(m_leaks.FindInFile(path, document.Lines));
        }

        var run = VisionLiveRunFolder.Load(folder);
        foreach (var shard in run.Shards)
        {
            if (run.FileOf(shard.AnnotationsFile) is { } coco)
            {
                documents++;
                findings.AddRange(m_leaks.FindInFile(coco, false));
            }

            if (run.FileOf(shard.ImagesFile) is { } archive)
            {
                archives++;
                try
                {
                    findings.AddRange(VisionLiveArchiveLeaks.Find(archive, m_leaks));
                }
                catch (Exception exception) when (exception is IOException or EndOfStreamException)
                {
                    findings.Add($"{shard.ImagesFile}: cannot be read to its end ({exception.GetType().Name}): not all of it was looked at");
                }
            }
        }

        foreach (var finding in findings)
            m_output.WriteLine($"{VisionLiveGuard.LOUD}LEAK: {finding}");

        if (findings.Count > 0)
        {
            m_output.WriteLine($"{VisionLiveGuard.LOUD}result   : ALARM: {findings.Count} place(s) in {documents} document(s) and {archives} archive(s) name a machine, a node, a path or a time");
            return VisionLiveExitCodes.ALARM;
        }

        m_output.WriteLine($"result   : OK: {documents} document(s) and {archives} archive(s) name no machine, user, node, path or time");
        return VisionLiveExitCodes.OK;
    }

    #endregion
}
