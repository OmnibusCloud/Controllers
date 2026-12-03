using System.Formats.Tar;
using ZstdSharp;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Mathlib's compiled files: fetched as one archive from the controller's own release, the archive
/// held to its pinned SHA-256 and size, its packed files unpacked by the toolchain's own
/// <c>leantar</c>, a few hundred at a time, and what Lean does not read of them removed. What is left
/// is read again file by file, and the list of it must be the profile's manifest, whose SHA-256 is
/// pinned: the files Lean will read, and no other.
/// </summary>
internal sealed class ProofProfilePartLibrary : ProofProfilePart
{
    #region Constants

    /// <summary>How many packed files one run of <c>leantar</c> unpacks: their names fit the longest command line of Windows.</summary>
    public const int BATCH = 512;

    /// <summary>The folder the archive's own entries are unpacked into, beside the part's files; removed before the part is held.</summary>
    private const string APART = "archive";

    /// <summary>How many files a packed file unpacks to, at most: the compiled module in its parts, its traces and hashes.</summary>
    private const int FILES_PACKED = 16;

    private const int BUFFER = 1 << 20;

    #endregion

    #region Fields

    private readonly ProofProfileLibrary m_library;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the part.
    /// </summary>
    /// <param name="library">The library's pins.</param>
    public ProofProfilePartLibrary(ProofProfileLibrary library)
    {
        ArgumentNullException.ThrowIfNull(library);

        m_library = library;
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public override async Task<ProofProfileList> MakeAsync(ProofProfileMaking making, CancellationToken token)
    {
        var archive = await making.FetchAsync(this, token).ConfigureAwait(false);
        var manifest = Unpack(archive, making, token);
        var list = making.Verify(this, m_library.Tree.Bytes, token);
        if (list.Sha256 != m_library.Tree.Sha256)
            throw new ProofProfileException(ProofProfileFault.Contents, "the unpacked library is not the one its manifest lists: " + Differences(manifest, list));

        return list;
    }

    /// <inheritdoc />
    public override ProofProfileNeed Need(Func<ProofProfileArchive, long> there)
    {
        return new ProofProfileNeed(Math.Max(0, m_library.Archive.Bytes - there(m_library.Archive)),
            m_library.UnpackedBytes + m_library.Packed * FILES_PACKED * ProofProfileNeed.FILE,
            m_library.Tree.Bytes + m_library.Tree.Files * ProofProfileNeed.FILE);
    }

    /// <inheritdoc />
    public override string? Judge(ProofProfileHeld held)
    {
        return held.List.Sha256 == Key ? null : "its list of files is not the profile's manifest";
    }

    /// <summary>
    /// Whether an error says that an archive itself cannot be read: it ends early, or is none. An error
    /// of the machine's own files is not one.
    /// </summary>
    /// <param name="error">The error.</param>
    /// <returns>True when the archive is damaged.</returns>
    public static bool IsDamage(Exception error)
    {
        return error is EndOfStreamException or InvalidDataException or FormatException or ArgumentException or NotSupportedException or ZstdException;
    }

    #endregion

    #region Tools

    /// <summary>Unpacks the archive, and what Lean reads of its packed files into the part's folder. Gives the manifest the archive holds.</summary>
    private ProofProfileList Unpack(string archive, ProofProfileMaking making, CancellationToken token)
    {
        var clock = making.Begin(this, ProofProfileStage.Unpack);
        var apart = Path.Combine(making.Staged, APART);
        Directory.CreateDirectory(apart);
        var unpacker = new ProofProfileUnpacker(apart, top: false, m_library.Packed + 3, m_library.Archive.Bytes);
        var batch = new List<string>();
        var packed = 0;
        var peak = 0L;
        try
        {
            using var file = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.Read, BUFFER, FileOptions.SequentialScan);
            using var tar = new TarReader(file, leaveOpen: true);
            while (tar.GetNextEntry() is { } entry)
            {
                if (unpacker.Take(entry, token) is not { } name || name is ProofProfileLibrary.MANIFEST or ProofProfileLibrary.LICENCE or ProofProfileLibrary.NOTICES)
                    continue;

                if (!IsPacked(name))
                    throw new ProofProfileException(ProofProfileFault.Archive, $"the library's archive holds {name}, which is none of its parts");

                packed++;
                batch.Add(name);
                if (batch.Count == BATCH)
                    peak = Math.Max(peak, Run(batch, apart, unpacker.Bytes, making, token));
            }

            unpacker.Finish();
        }
        catch (Exception exception) when (IsDamage(exception))
        {
            throw new ProofProfileException(ProofProfileFault.Archive, $"the library's archive cannot be read to its end ({exception.GetType().Name})", exception);
        }

        if (batch.Count > 0)
            peak = Math.Max(peak, Run(batch, apart, unpacker.Bytes, making, token));

        if (packed != m_library.Packed)
            throw new ProofProfileException(ProofProfileFault.Contents, $"the library's archive holds {packed} packed files, and {m_library.Packed} are pinned");

        var manifest = Manifest(apart);
        Prune(making.Files, manifest, token);
        foreach (var name in new[] { ProofProfileLibrary.LICENCE, ProofProfileLibrary.NOTICES })
        {
            if (File.Exists(Path.Combine(apart, name)))
                File.Move(Path.Combine(apart, name), Path.Combine(making.Staged, name));
        }

        if (!ProofProfileRemoval.Remove(making.Store.Folder, apart))
            throw new ProofProfileException(ProofProfileFault.Files, "what was unpacked of the library's archive could not be removed");

        making.Report.Add(new ProofProfileStepReport
        {
            Part = Kind, Stage = ProofProfileStage.Unpack, Seconds = clock.Elapsed.TotalSeconds, Bytes = unpacker.Bytes, Files = packed, PeakMemory = peak
        });
        return manifest;
    }

    /// <summary>Unpacks one batch of packed files with the toolchain's program, and removes them.</summary>
    private long Run(List<string> batch, string apart, long done, ProofProfileMaking making, CancellationToken token)
    {
        var toolchain = making.Toolchain ?? throw new InvalidOperationException("The library is unpacked with a toolchain.");
        var run = making.Tools.Unpack(toolchain, making.Files, batch.Select(name => $"../{APART}/{name}").ToList(), token);
        if (!run.Succeeded)
            throw new ProofProfileException(ProofProfileFault.Program, "the library could not be unpacked: " + run.Failure);

        foreach (var name in batch)
            File.Delete(ProofProfilePaths.Of(apart, name));

        batch.Clear();
        making.Show(this, ProofProfileStage.Unpack, done, m_library.Archive.Bytes);
        return run.PeakMemory;
    }

    /// <summary>The manifest the archive holds, which must be the pinned one.</summary>
    private ProofProfileList Manifest(string apart)
    {
        var file = Path.Combine(apart, ProofProfileLibrary.MANIFEST);
        var manifest = File.Exists(file) ? ProofProfileList.Read(File.ReadAllBytes(file)) : null;
        return manifest?.Sha256 == m_library.Tree.Sha256
            ? manifest
            : throw new ProofProfileException(ProofProfileFault.Contents, "the library's archive does not hold the profile's manifest");
    }

    /// <summary>Removes the files the manifest does not list, and the folders this leaves empty.</summary>
    private static void Prune(string folder, ProofProfileList manifest, CancellationToken token)
    {
        var listed = manifest.Entries.Select(entry => entry.Path).ToHashSet(StringComparer.Ordinal);
        foreach (var file in ProofProfileWalk.Files(folder).Where(file => !listed.Contains(file.Path)).ToList())
        {
            token.ThrowIfCancellationRequested();
            File.Delete(ProofProfilePaths.Of(folder, file.Path));
        }

        foreach (var inner in ProofProfileWalk.Folders(folder).OrderByDescending(inner => inner.Length).ToList())
        {
            if (!Directory.EnumerateFileSystemEntries(inner).Any())
                Directory.Delete(inner);
        }
    }

    private static bool IsPacked(string name)
    {
        return name.StartsWith(ProofProfileLibrary.PACKED_FOLDER, StringComparison.Ordinal) && name.EndsWith(ProofProfileLibrary.PACKED_SUFFIX, StringComparison.Ordinal)
            && name.LastIndexOf('/') == ProofProfileLibrary.PACKED_FOLDER.Length - 1;
    }

    private static string Differences(ProofProfileList manifest, ProofProfileList list)
    {
        var found = list.Entries.ToDictionary(entry => entry.Path, StringComparer.Ordinal);
        var missing = manifest.Entries.Where(entry => !found.ContainsKey(entry.Path)).ToList();
        var other = manifest.Entries.Where(entry => found.TryGetValue(entry.Path, out var seen) && seen != entry).ToList();
        var first = missing.Concat(other).Select(entry => entry.Path).FirstOrDefault() ?? "";
        return $"{missing.Count} of its {manifest.Entries.Count} files are missing and {other.Count} are others (the first: {first})";
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public override ProofProfilePartKind Kind => ProofProfilePartKind.Library;

    /// <inheritdoc />
    public override string Id => m_library.Id;

    /// <inheritdoc />
    public override string Key => m_library.Tree.Sha256;

    /// <inheritdoc />
    public override int Longest => m_library.Tree.Longest;

    /// <inheritdoc />
    public override ProofProfileArchive Archive => m_library.Archive;

    #endregion
}
