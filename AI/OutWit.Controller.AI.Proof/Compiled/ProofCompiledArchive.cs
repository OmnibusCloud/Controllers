using System.IO.Compression;
using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// Unpacks a compiled form's archive (a zip) into a folder, taking only the files its manifest lists, and nothing
/// outside the folder. The archive was held to its size and SHA-256 before it is opened, and its entries are still
/// taken as a stranger's:
/// <list type="bullet">
/// <item>a name must be one <see cref="ProofProfileNames"/> takes (no absolute path, no <c>..</c>, no backslash,
/// nothing a file name cannot be on some platform), and every file a listed one: an entry the manifest does not list
/// is refused, and so is an entry twice, case aside, on every platform alike;</item>
/// <item>a link is refused, and so is any entry that is not a plain file but for a folder's own entry, which is
/// passed over;</item>
/// <item>the entries, the files and their bytes are counted against the bounds of a compiled form (20,000 modules,
/// 16 GiB) before and while they are written, an entry's bytes against what its header declares;</item>
/// <item>every file is hashed as it is written, and one whose SHA-256 is not the manifest's is removed at once and
/// refused; a listed file the archive does not hold is refused at the end.</item>
/// </list>
/// Nothing Lean reads is in the folder before the whole archive was taken. A refusal is a
/// <see cref="ProofCompiledRefusal"/>; the folder is then the caller's to throw away.
/// </summary>
internal static class ProofCompiledArchive
{
    #region Constants

    /// <summary>The most entries an archive may hold: four files a module, and as many folders.</summary>
    public const int MOST_ENTRIES = 8 * ProofInputLimits.COMPILED_MODULES;

    private const int BUFFER = 1 << 20;
    private const int TYPE_MASK = 0xF000;
    private const int TYPE_FILE = 0x8000;
    private const int TYPE_FOLDER = 0x4000;

    #endregion

    #region Functions

    /// <summary>
    /// Unpacks an archive.
    /// </summary>
    /// <param name="archive">The archive's file.</param>
    /// <param name="files">The files its manifest lists.</param>
    /// <param name="folder">The folder; it exists and is empty.</param>
    /// <param name="token">Cancels the unpacking.</param>
    /// <param name="mostBytes">The most bytes the files may have together: those of a compiled form.</param>
    /// <param name="mostEntries">The most entries the archive may hold.</param>
    /// <returns>How many files, and their bytes.</returns>
    /// <exception cref="ProofCompiledRefusal">The archive is refused.</exception>
    /// <exception cref="IOException">The folder could not be written.</exception>
    /// <exception cref="OperationCanceledException">The unpacking was cancelled.</exception>
    public static (int Files, long Bytes) Unpack(string archive, ProofCompiledFiles files, string folder, CancellationToken token, long mostBytes = ProofInputLimits.COMPILED_BYTES,
        int mostEntries = MOST_ENTRIES)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(folder);

        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var bytes = 0L;
        try
        {
            using var zip = ZipFile.OpenRead(archive);
            if (zip.Entries.Count > mostEntries)
                throw Invalid($"the archive holds {zip.Entries.Count} entries; at most {mostEntries} are taken");

            foreach (var entry in zip.Entries)
            {
                token.ThrowIfCancellationRequested();
                if (IsFolder(entry))
                    continue;

                var name = Name(entry, files, taken);
                if (entry.Length < 0 || entry.Length > mostBytes - bytes)
                    throw Invalid($"the archive's files have more than {mostBytes} bytes");

                bytes += Write(entry, ProofProfilePaths.Of(folder, name), files.Digests[name], token);
                taken.Add(name);
            }
        }
        catch (InvalidDataException)
        {
            throw Invalid("the archive is no zip a node reads, or one of its entries cannot be read to its end");
        }
        catch (NotSupportedException)
        {
            throw Invalid("the archive holds an entry of a compression a node does not read");
        }

        var missing = files.Digests.Keys.FirstOrDefault(path => !taken.Contains(path));
        if (missing != null)
            throw new ProofCompiledRefusal(ProofCompiledWords.COMPILED_MISMATCH, $"the archive does not hold {ProofCompiledRefusal.Shown(missing)}, which the manifest lists");

        return (taken.Count, bytes);
    }

    #endregion

    #region Tools

    /// <summary>An entry's name, held to the rules: a plain file the manifest lists, taken once.</summary>
    private static string Name(ZipArchiveEntry entry, ProofCompiledFiles files, HashSet<string> taken)
    {
        var name = entry.FullName;
        if (ProofProfileNames.Refusal(name) is { } refusal)
            throw Invalid($"the archive holds an entry with {refusal} in its name: {ProofCompiledRefusal.Shown(name)}");

        var type = (entry.ExternalAttributes >> 16) & TYPE_MASK;
        if (type != 0 && type != TYPE_FILE)
            throw Invalid($"the archive's entry {ProofCompiledRefusal.Shown(name)} is a link or another entry than a file");

        if (taken.Contains(name))
            throw Invalid($"the archive holds {ProofCompiledRefusal.Shown(name)} twice, or twice but for the case of its letters");

        if (!files.Digests.ContainsKey(name))
            throw new ProofCompiledRefusal(ProofCompiledWords.COMPILED_MISMATCH, $"the archive holds {ProofCompiledRefusal.Shown(name)}, which the manifest does not list");

        // A name the manifest lists under other case would be another file on one system and the same on another.
        if (!files.Paths.Contains(name))
            throw new ProofCompiledRefusal(ProofCompiledWords.COMPILED_MISMATCH, $"the archive holds {ProofCompiledRefusal.Shown(name)}, which the manifest lists under other case");

        return name;
    }

    /// <summary>Writes one file, counting its bytes against its header and hashing them; a file of another digest is removed and refused.</summary>
    private static long Write(ZipArchiveEntry entry, string path, string digest, CancellationToken token)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string seen;
        var written = 0L;
        using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            using var input = entry.Open();
            using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, BUFFER);
            var buffer = new byte[BUFFER];
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                token.ThrowIfCancellationRequested();
                written += read;
                if (written > entry.Length)
                    throw Invalid($"the archive's entry {ProofCompiledRefusal.Shown(entry.FullName)} holds more bytes than its header declares");

                hash.AppendData(buffer, 0, read);
                output.Write(buffer, 0, read);
            }

            seen = Convert.ToHexStringLower(hash.GetHashAndReset());
        }

        if (written != entry.Length || !string.Equals(seen, digest, StringComparison.Ordinal))
        {
            File.Delete(path);
            throw new ProofCompiledRefusal(ProofCompiledWords.COMPILED_MISMATCH, $"the archive's {ProofCompiledRefusal.Shown(entry.FullName)} is not the file the manifest names by its SHA-256");
        }

        return written;
    }

    /// <summary>Whether an entry is a folder's own: a name that ends with a slash, no bytes, and no type that is another.</summary>
    private static bool IsFolder(ZipArchiveEntry entry)
    {
        var type = (entry.ExternalAttributes >> 16) & TYPE_MASK;
        return entry.FullName.EndsWith('/') && entry.Length == 0 && (type == 0 || type == TYPE_FOLDER);
    }

    private static ProofCompiledRefusal Invalid(string reason)
    {
        return new ProofCompiledRefusal(ProofCompiledWords.COMPILED_INVALID, reason);
    }

    #endregion
}
