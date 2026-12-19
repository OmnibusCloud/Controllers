using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Manifest;
using OutWit.Controller.AI.Proof.Model.Writing;
using static OutWit.Controller.AI.Proof.Certify.ProofReplayRecipe;
using static OutWit.Controller.AI.Proof.Certify.ProofReplayRecipeSteps;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The steps of a reader's recipe that give the solution's export, <c>solution.ndjson</c>, held to the certificate's
/// digest:
/// <list type="bullet">
/// <item>the export form: the blob held to its digest; when it is zstd, unpacked and the export held to its own;</item>
/// <item>the compiled form: the archive held to its digest and unpacked to the manifest's files only, as a node takes
/// them, by as many <c>unzip</c> steps as keep each line within what a command line of every platform takes (Windows
/// starts a program with at most 32,767 characters), each file held to its digest (<see cref="Blob"/>); then, once Mathlib is there, the revision's <c>leanexport</c> on
/// the solution's module with the names the comparator exports, as a node runs it: the files' folder on the search path
/// after Mathlib's, a theorem the files lack left out of the export rather than ending it (<see cref="Made"/>).</item>
/// </list>
/// </summary>
internal static class ProofReplayRecipeSolution
{
    #region Constants

    /// <summary>The longest line of an <c>unzip</c> step: well within the 32,767 characters Windows starts a program with.</summary>
    public const int MOST_LINE = 24_000;

    #endregion

    #region Functions

    /// <summary>The project's blob held to its digest, and what it gives before Mathlib is needed.</summary>
    /// <param name="manifest">The manifest.</param>
    /// <param name="exportSha256">The solution's export's digest.</param>
    /// <returns>The steps.</returns>
    public static IEnumerable<ProofCertificateRecipeStepData> Blob(ProofReplayManifestData manifest, string exportSha256)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        if (manifest.Export is { } export)
        {
            var packed = export.Compression == ProofRunWords.ZSTD;
            foreach (var check in Checks([File(packed ? SOLUTION_PACKED : SOLUTION_FILE, export.BlobSha256)]))
                yield return check;

            if (!packed)
                yield break;

            yield return Tool("zstd", ["-d", "-q", "-o", SOLUTION_FILE, SOLUTION_PACKED], [export.BlobSha256]);
            foreach (var check in Checks([File(SOLUTION_FILE, exportSha256)]))
                yield return check;

            yield break;
        }

        var compiled = manifest.Compiled!;
        var files = Files(compiled);
        foreach (var check in Checks([File(ARCHIVE_FILE, compiled.BlobSha256)]))
            yield return check;

        yield return Tool("mkdir", [COMPILED_FOLDER]);
        foreach (var members in Lines(files.Select(file => Member(file.Path))))
            yield return Tool("unzip", ["-q", ARCHIVE_FILE, .. members, "-d", COMPILED_FOLDER], [compiled.BlobSha256]);

        foreach (var check in Checks([.. files.Select(file => File($"{COMPILED_FOLDER}/{file.Path}", file.Sha256))]))
            yield return check;
    }

    /// <summary>The compiled form's export made from its files, and held to the certificate's digest; nothing for the export form.</summary>
    /// <param name="manifest">The manifest.</param>
    /// <param name="revision">The revision's Lean.</param>
    /// <param name="exportSha256">The export's digest, as machines made it.</param>
    /// <param name="names">The names the comparator exports.</param>
    /// <returns>The steps.</returns>
    public static IEnumerable<ProofCertificateRecipeStepData> Made(ProofReplayManifestData manifest, string revision, string exportSha256, IReadOnlyList<string> names)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        if (manifest.Compiled is not { } compiled)
            yield break;

        var export = Searching(Toolchain(revision, "lake", COMPILED_FOLDER,
            ["-d", $"../{MATHLIB_FOLDER}", "env", "leanexport", "--ignore-missing", compiled.SolutionModule!, "--", .. names], [compiled.BlobSha256]));
        export.Output = $"../{SOLUTION_FILE}";
        yield return export;

        foreach (var check in Checks([File(SOLUTION_FILE, exportSha256)]))
            yield return check;
    }

    #endregion

    #region Tools

    /// <summary>The files of the manifest's modules in its order: of each module its <c>.olean</c>, then the others it names a digest of.</summary>
    private static List<ProofCertificateCheckData> Files(ProofReplayManifestCompiledData compiled)
    {
        var files = new List<ProofCertificateCheckData>();
        foreach (var module in compiled.Modules)
        {
            foreach (var (digest, ending) in new[] { (module.Olean, ".olean"), (module.OleanServer, ".olean.server"), (module.OleanPrivate, ".olean.private"), (module.Ir, ".ir") })
            {
                if (digest is not null && ProofCompiledFiles.PathOf(module.Module, ending) is { } path)
                    files.Add(File(path, digest));
            }
        }

        return files;
    }

    /// <summary>The members of the <c>unzip</c> steps, in order: as many to a step as keep its line within <see cref="MOST_LINE"/>.</summary>
    private static IEnumerable<List<string>> Lines(IEnumerable<string> members)
    {
        var fixedPart = $"unzip -q {ARCHIVE_FILE} -d {COMPILED_FOLDER}".Length;
        var line = new List<string>();
        var length = fixedPart;
        foreach (var member in members)
        {
            var added = 1 + ProofCertificateCommand.Quoted(member).Length;
            if (line.Count > 0 && length + added > MOST_LINE)
            {
                yield return line;
                line = [];
                length = fixedPart;
            }

            line.Add(member);
            length += added;
        }

        if (line.Count > 0)
            yield return line;
    }

    /// <summary>A file as <c>unzip</c> takes a member's name: a pattern, in which a <c>[</c> would open a set, so that one stands as the set of itself.</summary>
    private static string Member(string path)
    {
        return path.Replace("[", "[[]", StringComparison.Ordinal);
    }

    #endregion
}
