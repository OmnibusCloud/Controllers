using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The files of an environment Lean reads, as a profile's manifest lists them: those of a compiled module below a
/// folder of compiled modules (<c>.lake/build/lib/lean/</c> of Mathlib and of each of its packages), five of each
/// module (<c>.olean</c>, <c>.olean.server</c>, <c>.olean.private</c>, and the code its interpreter runs,
/// <c>.ir</c> with its signatures in <c>.ir.sig</c>). What Mathlib's packed files hold beside them (the language
/// server's <c>.ilean</c>, C files, Lake's traces and hashes) is not read when a file is checked and is not
/// listed. The same rules as the recipe of the <c>check</c> profile's asset, so that a replay profile's manifest is
/// made as that one was.
/// </summary>
internal static class ProofProfileEnvironment
{
    #region Constants

    /// <summary>Where the compiled modules of a package are, as a part of a path.</summary>
    private const string LIBRARY = "/build/lib/lean/";

    /// <summary>The kinds of the files Lean reads, by the endings of their names, the longest ending first.</summary>
    private static readonly (string Kind, string[] Endings)[] KINDS =
    [
        (ProofDocumentWords.OLEAN_SERVER, [".olean.server"]),
        (ProofDocumentWords.OLEAN_PRIVATE, [".olean.private"]),
        (ProofDocumentWords.OLEAN, [".olean"]),
        (ProofDocumentWords.IR, [".ir", ".ir.sig"])
    ];

    #endregion

    #region Functions

    /// <summary>The kind of a file Lean reads; null for a file it does not.</summary>
    /// <param name="path">The file's path below the environment's folder, with forward slashes.</param>
    /// <returns>The kind, a word of the documents.</returns>
    public static string? KindOf(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        if (!("/" + path).Contains(LIBRARY, StringComparison.Ordinal))
            return null;

        foreach (var (kind, endings) in KINDS)
        {
            if (endings.Any(ending => path.EndsWith(ending, StringComparison.Ordinal)))
                return kind;
        }

        return null;
    }

    /// <summary>
    /// Removes from an unpacked folder every file Lean does not read, and every folder this leaves empty.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="token">Cancels the removal.</param>
    /// <returns>How many files were removed.</returns>
    /// <exception cref="IOException">A file could not be removed.</exception>
    /// <exception cref="UnauthorizedAccessException">A file may not be removed.</exception>
    /// <exception cref="OperationCanceledException">The removal was cancelled.</exception>
    public static int Prune(string folder, CancellationToken token)
    {
        var removed = 0;
        foreach (var file in ProofProfileWalk.Files(folder).Where(file => file.IsLink || KindOf(file.Path) == null).ToList())
        {
            token.ThrowIfCancellationRequested();
            File.Delete(ProofProfilePaths.Of(folder, file.Path));
            removed++;
        }

        foreach (var inner in ProofProfileWalk.Folders(folder).OrderByDescending(inner => inner.Length).ToList())
        {
            if (!Directory.EnumerateFileSystemEntries(inner).Any())
                Directory.Delete(inner);
        }

        return removed;
    }

    /// <summary>
    /// The digests of a manifest by kind: the SHA-256 of its lines of each kind alone, in the documents' order of
    /// kinds; a kind it holds no file of is left out.
    /// </summary>
    /// <param name="manifest">The manifest.</param>
    /// <returns>The digests.</returns>
    public static List<ProofProfileKindData> ByKind(ProofProfileList manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        var digests = new List<ProofProfileKindData>();
        foreach (var kind in ProofDocumentWords.KINDS)
        {
            var entries = manifest.Entries.Where(entry => KindOf(entry.Path) == kind).ToList();
            if (entries.Count > 0)
                digests.Add(new ProofProfileKindData { Kind = kind, Sha256 = new ProofProfileList(entries).Sha256 });
        }

        return digests;
    }

    #endregion
}
