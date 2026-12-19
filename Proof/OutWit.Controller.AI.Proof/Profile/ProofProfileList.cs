using System.Buffers;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The files of an unpacked folder, each with its path, its size and its SHA-256, in one canonical
/// encoding whose SHA-256 stands for the whole folder. One line a file, sorted by path: the path
/// below the folder with forward slashes, the size in bytes, the SHA-256 in lower-case hex,
/// separated by tabs, each line ended by a line feed, in UTF-8. The list of a profile's environment
/// in this encoding is the profile's manifest, and its SHA-256 the profile's identity.
/// <para>
/// The list of a toolchain holds two things more, as a fourth field: <c>x</c> for a file its owner
/// may run (Linux, macOS), and <c>l</c> for a symbolic link, which is listed as a file whose
/// contents are the text of its target. A list without such files has three fields a line.
/// </para>
/// </summary>
internal sealed class ProofProfileList
{
    #region Constants

    /// <summary>The most lines a list is read to: several times the largest there is.</summary>
    public const int MOST_LINES = 200_000;

    private const string PROGRAM = "x";
    private const string LINK = "l";
    private const int DIGEST_LENGTH = 64;
    private const int BUFFER = 1 << 20;

    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    #endregion

    #region Fields

    private readonly byte[] m_encoded;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a list of entries.
    /// </summary>
    /// <param name="entries">The entries, in any order, no two of one path.</param>
    /// <exception cref="ArgumentNullException">The entries are null.</exception>
    public ProofProfileList(IEnumerable<ProofProfileEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        Entries = entries.OrderBy(entry => entry.Path, StringComparer.Ordinal).ToList();
        m_encoded = UTF8.GetBytes(string.Concat(Entries.Select(Line)));
        Sha256 = Convert.ToHexStringLower(SHA256.HashData(m_encoded));
        Bytes = Entries.Sum(entry => entry.Size);
        Longest = Entries.Count == 0 ? 0 : Entries.Max(entry => entry.Path.Length);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads a list from its encoding, and only from its canonical one: what is taken encodes to
    /// the same bytes again.
    /// </summary>
    /// <param name="encoded">The bytes.</param>
    /// <returns>The list; null when the bytes are not the canonical encoding of one.</returns>
    /// <exception cref="ArgumentNullException">The bytes are null.</exception>
    public static ProofProfileList? Read(byte[] encoded)
    {
        ArgumentNullException.ThrowIfNull(encoded);

        string text;
        try
        {
            text = UTF8.GetString(encoded);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }

        if (text.Length == 0 || text[^1] != '\n')
            return null;

        var entries = new List<ProofProfileEntry>();
        var before = "";
        foreach (var range in text.AsSpan(0, text.Length - 1).Split('\n'))
        {
            var entry = entries.Count < MOST_LINES ? EntryOf(text[range]) : null;
            if (entry == null || string.CompareOrdinal(entry.Path, before) <= 0)
                return null;

            entries.Add(entry);
            before = entry.Path;
        }

        var list = new ProofProfileList(entries);
        return list.m_encoded.AsSpan().SequenceEqual(encoded) ? list : null;
    }

    /// <summary>
    /// Reads every file of a folder and lists it.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="read">Told the bytes read so far, from several threads; null: nobody is told.</param>
    /// <param name="token">Cancels the reading.</param>
    /// <returns>The list.</returns>
    /// <exception cref="IOException">A file could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">A file may not be read.</exception>
    /// <exception cref="OperationCanceledException">The reading was cancelled.</exception>
    public static ProofProfileList Of(string folder, Action<long>? read, CancellationToken token)
    {
        var files = ProofProfileWalk.Files(folder).ToList();
        var entries = new ProofProfileEntry[files.Count];
        var done = 0L;
        ProofProfileParallel.For(files.Count, index =>
        {
            entries[index] = EntryOf(folder, files[index], bytes => read?.Invoke(Interlocked.Add(ref done, bytes)), token);
        }, token);
        return new ProofProfileList(entries);
    }

    /// <summary>
    /// Looks whether a folder has every file of the list, each of its size: without reading any. A
    /// program must still be one its owner may run, and a link lead where it did. Files beside the
    /// list are not looked at.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>What is not as listed, in words without the folder's own path; null when everything is.</returns>
    /// <exception cref="IOException">The folder could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder may not be read.</exception>
    public string? Lacks(string folder)
    {
        var held = Directory.Exists(folder)
            ? ProofProfileWalk.Files(folder).ToDictionary(file => file.Path, StringComparer.Ordinal)
            : [];
        var missing = 0;
        var other = 0;
        var first = "";
        foreach (var entry in Entries)
        {
            var found = held.TryGetValue(entry.Path, out var file);
            if (found && IsAsListed(folder, entry, file!))
                continue;

            missing += found ? 0 : 1;
            other += found ? 1 : 0;
            first = first.Length == 0 ? entry.Path : first;
        }

        return missing + other == 0 ? null : $"of its {Entries.Count} files {missing} are missing and {other} are not of their size or kind (the first: {first})";
    }

    /// <summary>The list's canonical encoding.</summary>
    /// <returns>The bytes; the caller's own.</returns>
    public byte[] Encode()
    {
        return [.. m_encoded];
    }

    #endregion

    #region Tools

    private static bool IsAsListed(string folder, ProofProfileEntry entry, ProofProfileFile file)
    {
        var path = ProofProfilePaths.Of(folder, entry.Path);
        if (entry.Mark == ProofProfileMark.Link)
            return file.IsLink && OfLink(path, entry.Path) == entry;

        return !file.IsLink && file.Size == entry.Size && (entry.Mark != ProofProfileMark.Program || IsProgram(path));
    }

    private static string Line(ProofProfileEntry entry)
    {
        var mark = entry.Mark switch { ProofProfileMark.Program => "\t" + PROGRAM, ProofProfileMark.Link => "\t" + LINK, _ => "" };
        return string.Create(CultureInfo.InvariantCulture, $"{entry.Path}\t{entry.Size}\t{entry.Sha256}{mark}\n");
    }

    private static ProofProfileEntry? EntryOf(string line)
    {
        var fields = line.Split('\t');
        if (fields.Length is < 3 or > 4 || ProofProfileNames.Refusal(fields[0]) != null)
            return null;

        if (!long.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var size))
            return null;

        if (fields[2].Length != DIGEST_LENGTH || fields[2].Any(digit => !char.IsAsciiHexDigitLower(digit)))
            return null;

        return (fields.Length == 4 ? fields[3] : "") switch
        {
            PROGRAM => new ProofProfileEntry(fields[0], size, fields[2], ProofProfileMark.Program),
            LINK => new ProofProfileEntry(fields[0], size, fields[2], ProofProfileMark.Link),
            "" when fields.Length == 3 => new ProofProfileEntry(fields[0], size, fields[2]),
            _ => null
        };
    }

    private static ProofProfileEntry EntryOf(string folder, ProofProfileFile file, Action<long> read, CancellationToken token)
    {
        var path = ProofProfilePaths.Of(folder, file.Path);
        if (file.IsLink)
            return OfLink(path, file.Path);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, FileOptions.SequentialScan);
        var buffer = ArrayPool<byte>.Shared.Rent(BUFFER);
        try
        {
            var size = 0L;
            int count;
            while ((count = RandomAccess.Read(handle, buffer, size)) > 0)
            {
                token.ThrowIfCancellationRequested();
                hash.AppendData(buffer, 0, count);
                size += count;
                read(count);
            }

            return new ProofProfileEntry(file.Path, size, Convert.ToHexStringLower(hash.GetHashAndReset()), IsProgram(path) ? ProofProfileMark.Program : ProofProfileMark.None);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static ProofProfileEntry OfLink(string path, string name)
    {
        var target = UTF8.GetBytes(new FileInfo(path).LinkTarget ?? "");
        return new ProofProfileEntry(name, target.Length, Convert.ToHexStringLower(SHA256.HashData(target)), ProofProfileMark.Link);
    }

    private static bool IsProgram(string path)
    {
        return !OperatingSystem.IsWindows() && File.GetUnixFileMode(path).HasFlag(UnixFileMode.UserExecute);
    }

    #endregion

    #region Properties

    /// <summary>The files, sorted by path.</summary>
    public IReadOnlyList<ProofProfileEntry> Entries { get; }

    /// <summary>The SHA-256 of the encoding, in lower-case hex: it stands for the whole folder.</summary>
    public string Sha256 { get; }

    /// <summary>The bytes of the files.</summary>
    public long Bytes { get; }

    /// <summary>The length of the longest path.</summary>
    public int Longest { get; }

    #endregion
}
