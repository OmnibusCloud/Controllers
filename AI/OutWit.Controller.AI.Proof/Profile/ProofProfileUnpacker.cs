using System.Formats.Tar;
using System.IO.Compression;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Writes the entries of a tar or a zip into a folder, and nothing outside it. The archive was held to its
/// pinned SHA-256 before it is opened, and its entries are still taken as a stranger's:
/// <list type="bullet">
/// <item>a name must be one <see cref="ProofProfileNames"/> takes, and be new: an entry never writes over
/// another;</item>
/// <item>an entry below a link is refused, and a symbolic link must lead inside the folder, by a path
/// that goes through no other link (<see cref="Finish"/>);</item>
/// <item>plain files, folders, symbolic links and hard links are unpacked (a hard link as a copy of
/// the file it names), any other kind of entry is refused, and so is a symbolic link on
/// Windows;</item>
/// <item>the files and their bytes are counted against the pinned figures before they are
/// written, and a file that has other bytes than its entry states is refused.</item>
/// </list>
/// On Linux and macOS a file keeps the mode the archive gives it, but for the rights of others to
/// write it and for the bits that run it as another user; its owner may always read and write it. A
/// refusal is a <see cref="ProofProfileException"/>: the folder is then the caller's to throw away.
/// </summary>
internal sealed class ProofProfileUnpacker
{
    #region Constants

    private const int BUFFER = 1 << 20;

    private const UnixFileMode KEPT = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
        | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

    private const UnixFileMode OWNER = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private const UnixFileMode PLAIN = OWNER | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    #endregion

    #region Fields

    private readonly string m_folder;
    private readonly bool m_top;
    private readonly long m_mostFiles;
    private readonly long m_mostBytes;
    private readonly Dictionary<string, TarEntryType> m_made;
    private readonly List<(string Name, string Target)> m_links = [];
    private readonly byte[] m_buffer = new byte[BUFFER];
    private string m_topName = "";

    #endregion

    #region Constructors

    /// <summary>
    /// Starts unpacking into a folder.
    /// </summary>
    /// <param name="folder">The folder; it exists and is empty.</param>
    /// <param name="top">Whether everything in the archive is under one top folder, which is left out.</param>
    /// <param name="mostFiles">The most files the archive may hold, links among them.</param>
    /// <param name="mostBytes">The most bytes its files may have.</param>
    public ProofProfileUnpacker(string folder, bool top, long mostFiles, long mostBytes)
    {
        m_folder = Path.GetFullPath(folder);
        m_top = top;
        m_mostFiles = mostFiles;
        m_mostBytes = mostBytes;

        // Where the file system takes two names that differ by case for one, so does this.
        m_made = new Dictionary<string, TarEntryType>(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Writes one entry.
    /// </summary>
    /// <param name="entry">The entry, at its place in the archive.</param>
    /// <param name="token">Cancels the writing.</param>
    /// <returns>The file's name below the folder; null for an entry that is no file (a folder, the archive's own notes).</returns>
    /// <exception cref="ProofProfileException">The entry is refused, or cannot be written.</exception>
    /// <exception cref="OperationCanceledException">The writing was cancelled.</exception>
    public string? Take(TarEntry entry, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(entry);
        token.ThrowIfCancellationRequested();

        if (entry.EntryType == TarEntryType.GlobalExtendedAttributes)
            return null;

        var folder = entry.EntryType == TarEntryType.Directory;
        var name = Named(folder && entry.Name.EndsWith('/') ? entry.Name[..^1] : entry.Name, folder);
        if (name.Length == 0)
            return null;

        try
        {
            Parents(name);
            if (folder)
            {
                Folder(name);
                return null;
            }

            if (m_made.ContainsKey(name))
                throw Refused(name, "its name is there already");

            switch (entry.EntryType)
            {
                case TarEntryType.RegularFile or TarEntryType.V7RegularFile:
                    Count(name, entry.Length);
                    Write(name, entry.Length, entry.DataStream, entry.Mode, token);
                    break;

                case TarEntryType.SymbolicLink:
                    Count(name, entry.LinkName.Length);
                    Link(name, entry.LinkName);
                    break;

                case TarEntryType.HardLink:
                    Copy(name, entry.LinkName);
                    break;

                default:
                    throw Refused(name, $"it is an entry of the kind {entry.EntryType}");
            }
        }
        catch (EndOfStreamException)
        {
            throw;
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            throw ProofProfileException.Files("the archive could not be unpacked", exception);
        }

        m_made[name] = entry.EntryType;
        return name;
    }

    /// <summary>
    /// Writes one entry of a zip: a plain file or a folder, whatever else its attributes may say.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <param name="token">Cancels the writing.</param>
    /// <exception cref="ProofProfileException">The entry is refused, or cannot be written.</exception>
    /// <exception cref="OperationCanceledException">The writing was cancelled.</exception>
    public void Take(ZipArchiveEntry entry, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(entry);
        token.ThrowIfCancellationRequested();

        var folder = entry.FullName.EndsWith('/');
        var name = Named(folder ? entry.FullName[..^1] : entry.FullName, folder);
        if (name.Length == 0)
            return;

        try
        {
            Parents(name);
            if (folder)
            {
                Folder(name);
                return;
            }

            if (m_made.ContainsKey(name))
                throw Refused(name, "its name is there already");

            Count(name, entry.Length);
            using var data = entry.Open();
            Write(name, entry.Length, data, PLAIN, token);
            if (data.ReadByte() >= 0)
                throw Refused(name, $"it holds more than the {entry.Length} bytes it states");
        }
        catch (EndOfStreamException)
        {
            throw;
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            throw ProofProfileException.Files("the archive could not be unpacked", exception);
        }

        m_made[name] = TarEntryType.RegularFile;
    }

    /// <summary>
    /// Ends the unpacking: every symbolic link leads where its text says only when no folder on its
    /// way is a link itself, so a way through another link is refused.
    /// </summary>
    /// <exception cref="ProofProfileException">A link leads through another.</exception>
    public void Finish()
    {
        foreach (var (name, target) in m_links)
        {
            for (var slash = target.IndexOf('/'); slash >= 0; slash = target.IndexOf('/', slash + 1))
            {
                if (IsLink(target[..slash]))
                    throw Refused(name, "it leads through another link");
            }
        }
    }

    #endregion

    #region Tools

    /// <summary>An entry's name below the folder, held to the rules; empty for the top folder itself.</summary>
    private string Named(string given, bool folder)
    {
        if (ProofProfileNames.Refusal(given) is { } refusal)
            throw new ProofProfileException(ProofProfileFault.Archive, $"the archive holds an entry with {refusal} in its name: it is not unpacked");

        if (!m_top)
            return given;

        var slash = given.IndexOf('/');
        var top = slash < 0 ? given : given[..slash];
        if (m_topName.Length == 0)
            m_topName = top;

        if (top != m_topName || (slash < 0 && !folder))
            throw Refused(given, "it is beside the archive's one top folder");

        return slash < 0 ? "" : given[(slash + 1)..];
    }

    /// <summary>Makes the folders above a name; a file or a link in a folder's place is refused.</summary>
    private void Parents(string name)
    {
        for (var slash = name.IndexOf('/'); slash >= 0; slash = name.IndexOf('/', slash + 1))
            Folder(name[..slash]);
    }

    private void Folder(string name)
    {
        if (m_made.TryGetValue(name, out var made))
        {
            if (made != TarEntryType.Directory)
                throw Refused(name, "a file or a link is in a folder's place");

            return;
        }

        Directory.CreateDirectory(PathOf(name));
        m_made[name] = TarEntryType.Directory;
    }

    private void Count(string name, long bytes)
    {
        if (bytes < 0 || Files + 1 > m_mostFiles || bytes > m_mostBytes - Bytes)
            throw Refused(name, $"the archive holds more than its {m_mostFiles} files of {m_mostBytes} bytes");

        Files++;
        Bytes += bytes;
    }

    private void Write(string name, long bytes, Stream? data, UnixFileMode mode, CancellationToken token)
    {
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None, BufferSize = 0 };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = (mode & KEPT) | OWNER;

        using var file = new FileStream(PathOf(name), options);
        var left = bytes;
        while (left > 0)
        {
            token.ThrowIfCancellationRequested();
            var read = data?.Read(m_buffer, 0, (int)Math.Min(left, m_buffer.Length)) ?? 0;
            if (read == 0)
                throw new EndOfStreamException();

            file.Write(m_buffer, 0, read);
            left -= read;
        }

        // The mode a file is made with is what the process's own mask leaves of it: set as it is meant.
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(file.SafeFileHandle, (mode & KEPT) | OWNER);
    }

    private void Link(string name, string target)
    {
        if (OperatingSystem.IsWindows())
            throw Refused(name, "it is a symbolic link, which is not unpacked on Windows");

        var leads = ProofProfileNames.Target(name, target) ?? throw Refused(name, "it is a link that leads out of the archive's own folder");
        File.CreateSymbolicLink(PathOf(name), target);
        m_links.Add((name, leads));
    }

    /// <summary>A hard link: the file it names, unpacked before it, once more.</summary>
    private void Copy(string name, string target)
    {
        var source = Named(target, folder: false);
        if (!m_made.TryGetValue(source, out var made) || made is TarEntryType.Directory or TarEntryType.SymbolicLink)
            throw Refused(name, "it is a hard link to no file before it");

        var path = PathOf(source);
        Count(name, new FileInfo(path).Length);
        File.Copy(path, PathOf(name));
    }

    private bool IsLink(string name)
    {
        return m_made.TryGetValue(name, out var made) && made == TarEntryType.SymbolicLink;
    }

    private string PathOf(string name)
    {
        return ProofProfilePaths.Of(m_folder, name);
    }

    private static ProofProfileException Refused(string name, string why)
    {
        return new ProofProfileException(ProofProfileFault.Archive, $"the archive's entry {name} is not unpacked: {why}");
    }

    #endregion

    #region Properties

    /// <summary>The files written so far, links among them.</summary>
    public int Files { get; private set; }

    /// <summary>The bytes of the files written so far.</summary>
    public long Bytes { get; private set; }

    #endregion
}
