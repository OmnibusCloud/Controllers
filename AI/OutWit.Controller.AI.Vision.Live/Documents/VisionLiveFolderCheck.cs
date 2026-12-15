using OutWit.Controller.AI.Vision.Live.Leaks;
using OutWit.Controller.AI.Vision.Model;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// Holds a run's folder to everything the tool can hold it to without the server: the five documents and every shard's
/// COCO file to their schemas; the documents to each other (<see cref="VisionLiveConsistency"/>); the COCO files to the
/// format and to the samples (<see cref="VisionLiveCoco"/>); the archives that were fetched by their headers and a sample
/// whole (<see cref="VisionLiveArchives"/>); with a Python, the COCO files in pycocotools (<see cref="VisionLivePython"/>);
/// and every document and archive to the rule that nothing of a machine is named (<see cref="VisionLiveLeaks"/>,
/// <see cref="VisionLiveArchiveLeaks"/>). What it finds is printed loudly, a line a finding, and never the value.
/// </summary>
internal sealed class VisionLiveFolderCheck
{
    #region Constants

    /// <summary>The most violations printed.</summary>
    public const int SHOWN_VIOLATIONS = 30;

    #endregion

    #region Fields

    private readonly TextWriter m_output;

    private readonly VisionLiveLeaks m_leaks;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the check.
    /// </summary>
    /// <param name="output">Where the lines go.</param>
    /// <param name="leaks">The rule of what no document or archive may name.</param>
    public VisionLiveFolderCheck(TextWriter output, VisionLiveLeaks leaks)
    {
        m_output = output;
        m_leaks = leaks;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Holds a folder.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="inputs">The manifest, the inputs' digests, the Python and the sample.</param>
    /// <returns>The folder as read, and what it came to.</returns>
    public (VisionLiveRunFolder Run, VisionLiveFolderVerdict Verdict) Check(string folder, VisionLiveCheckInputs inputs)
    {
        var verdict = new VisionLiveFolderVerdict();
        foreach (var document in VisionLiveDocuments.ALL)
            Schema(folder, document, verdict);

        var run = VisionLiveRunFolder.Load(folder);
        var cocoSchema = VisionLiveDocuments.SchemaOf(VisionLiveDocuments.COCO_SCHEMA);
        int present = 0, valid = 0;
        foreach (var shard in run.Shards)
        {
            var path = run.FileOf(shard.AnnotationsFile);
            if (path == null)
                continue;

            present++;
            var held = VisionLiveDocumentCheck.CheckFile(path, cocoSchema, false);
            if (held.IsValid)
                valid++;
            else
            {
                verdict.Invalid.Add(shard.AnnotationsFile);
                m_output.WriteLine($"{VisionLiveGuard.LOUD}{shard.AnnotationsFile,-18} DOES NOT HOLD TO {cocoSchema.Name}");
                foreach (var error in held.Errors)
                    m_output.WriteLine($"{VisionLiveGuard.LOUD}  {error}");
            }

            verdict.Leaks.AddRange(m_leaks.FindInFile(path, false));
        }

        m_output.WriteLine($"  {"COCO files",-18} {present} of {run.Shards.Count} shard(s) in the folder, {valid} valid ({cocoSchema.Name})");

        var coco = new VisionLiveCoco(run, inputs.Manifest, verdict.Violations);
        verdict.Coco = coco.CheckAll();
        var templateSha256 = inputs.TemplateSha256 ?? RunInput(run, "template");
        var manifestSha256 = inputs.ManifestSha256 ?? RunInput(run, "manifest");
        var complete = present == run.Shards.Count;
        new VisionLiveConsistency(run, verdict.Violations).Check(complete ? coco.Totals : null, complete ? verdict.Coco.Annotations : null, templateSha256, manifestSha256);
        verdict.Archives = new VisionLiveArchives(run, verdict.Violations).CheckAll(inputs.Sample);

        foreach (var shard in run.Shards)
        {
            if (run.FileOf(shard.ImagesFile) is { } archive)
                verdict.Leaks.AddRange(VisionLiveArchiveLeaks.Find(archive, m_leaks));
        }

        if (inputs.Python != null)
        {
            var (files, annotations, failures) = VisionLivePython.Run(inputs.Python, folder);
            verdict.PythonRan = true;
            verdict.Python = (files, annotations);
            verdict.PythonFailures.AddRange(failures);
        }

        Print(verdict, run);
        return (run, verdict);
    }

    #endregion

    #region Tools

    private void Schema(string folder, VisionLiveDocument document, VisionLiveFolderVerdict verdict)
    {
        var (file, lines) = (document.File, document.Lines);
        var path = Path.Combine(folder, file);
        if (!File.Exists(path))
        {
            verdict.Missing.Add(file);
            m_output.WriteLine($"{VisionLiveGuard.LOUD}{file,-18} IS NOT THERE");
            return;
        }

        // A document of an earlier version is said to be one: its schema is not the one beside the tool, and the faults
        // that schema would find in it say nothing of the run.
        if (!lines && VisionLiveJson.Read(path) is { } read && VisionDocumentWords.PREVIOUS_SCHEMAS.Contains(VisionLiveJson.Text(read, "schema")))
        {
            m_output.WriteLine($"{VisionLiveGuard.LOUD}{file,-18} IS {VisionLiveJson.Text(read, "schema")}, WHICH VISION 1.0.0 WROTE: "
                               + $"this vision-live reads {document.Format} (Vision 1.0.1 and later); check the run with the vision-live of its version");
            verdict.Invalid.Add(file);
            verdict.Leaks.AddRange(m_leaks.FindInFile(path, lines));
            return;
        }

        var schema = VisionLiveDocuments.SchemaOf(document.Schema);
        var held = VisionLiveDocumentCheck.CheckFile(path, schema, lines);
        var size = lines ? $"{held.Items} row(s), {held.Bytes} bytes" : $"{held.Bytes} bytes";
        m_output.WriteLine(held.IsValid
            ? $"  {file,-18} {size}: valid ({schema.Name})"
            : $"{VisionLiveGuard.LOUD}{file,-18} {size}: DOES NOT HOLD TO {schema.Name} ({held.Faulty} faulty)");
        foreach (var error in held.Errors)
            m_output.WriteLine($"{VisionLiveGuard.LOUD}  {error}");

        if (!held.IsValid)
            verdict.Invalid.Add(file);

        verdict.Leaks.AddRange(m_leaks.FindInFile(path, lines));
    }

    private void Print(VisionLiveFolderVerdict verdict, VisionLiveRunFolder run)
    {
        var (present, shards, whole, bytes) = verdict.Archives;
        m_output.WriteLine($"  {"archives",-18} {present} of {shards} in the folder ({bytes / 1048576.0:F1} MiB): every one by its size, SHA-256 and headers; {whole} checked whole");
        m_output.WriteLine($"  {"COCO",-18} {verdict.Coco.Files} file(s), {verdict.Coco.Annotations} annotation(s) held by the model's RLE decoder");
        if (verdict.PythonRan)
        {
            m_output.WriteLine(verdict.PythonFailures.Count == 0
                ? $"  {"pycocotools",-18} {verdict.Python.Files} file(s), {verdict.Python.Annotations} annotation(s) loaded, every mask round-tripped"
                : $"{VisionLiveGuard.LOUD}{"pycocotools",-18} {verdict.PythonFailures.Count} FAILURE(S)");
            foreach (var failure in verdict.PythonFailures.Take(SHOWN_VIOLATIONS))
                m_output.WriteLine($"{VisionLiveGuard.LOUD}  {failure}");
        }

        if (verdict.Violations.Count == 0)
            m_output.WriteLine($"  {"together",-18} the documents, the COCO files and the archives agree with each other");
        else
        {
            m_output.WriteLine($"{VisionLiveGuard.LOUD}{"together",-18} {verdict.Violations.Count} RULE(S) DO NOT HOLD");
            foreach (var violation in verdict.Violations.Take(SHOWN_VIOLATIONS))
                m_output.WriteLine($"{VisionLiveGuard.LOUD}  {violation.Rule}: {violation.Detail}");
        }

        foreach (var leak in verdict.Leaks)
            m_output.WriteLine($"{VisionLiveGuard.LOUD}LEAK: {leak}");
    }

    private static string? RunInput(VisionLiveRunFolder run, string input)
    {
        return run.Run is { } record && VisionLiveJson.At(record, input, "sha256").ValueKind == System.Text.Json.JsonValueKind.String
            ? VisionLiveJson.Text(record, input, "sha256")
            : null;
    }

    #endregion
}
