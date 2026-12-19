using System.Formats.Tar;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Profile;
using ZstdSharp;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// A small profile the tests prepare in place of the real one: a toolchain's archive of a few files
/// under one top folder, compressed with zstd as Lean's is; a library's archive with its manifest,
/// its licence and packed files in a form of the tests' own (<see cref="ProofProfileToolsFake"/>
/// unpacks them); and the pins that name them. The same version and size give the same bytes in every
/// process, so a process a test starts prepares the same profile.
/// </summary>
internal sealed class ProofProfileSample
{
    #region Constants

    /// <summary>How many packed files the library has: more than one batch.</summary>
    public const int PACKED = 50;

    private const string TOP = "lean-sample/";

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a profile.
    /// </summary>
    /// <param name="version">Its version: another one has other files.</param>
    /// <param name="filler">How many bytes that do not compress each archive has beside its files.</param>
    public ProofProfileSample(int version = 1, int filler = 1 << 20)
    {
        Version = version;
        ToolchainFiles = Toolchain(version, filler);
        ToolchainArchive = Compress(Tar(ToolchainFiles.Select(file => (TOP + file.Name, file.Bytes, file.Mode))));
        LibraryFiles = Library(version, filler);
        Manifest = List(LibraryFiles.Select(file => (file.Name, file.Bytes, (UnixFileMode)0)));
        LibraryArchive = Tar(PackedFiles(LibraryFiles));
        Module = Encoding.UTF8.GetBytes($"the compiled module of version {version}");
    }

    #endregion

    #region Functions

    /// <summary>The pins of the profile.</summary>
    /// <param name="toolchain">Where the toolchain's archive is.</param>
    /// <param name="library">Where the library's archive is.</param>
    /// <param name="git">The portable git; null: none is pinned, as on Linux and macOS.</param>
    /// <returns>The set.</returns>
    public ProofProfileSet Set(string toolchain, string library, ProofProfileToolchain? git = null)
    {
        var origins = new ProofProfileOrigins([], loopback: true);
        var tree = List(ToolchainFiles);
        return new ProofProfileSet
        {
            Toolchain = new ProofProfileToolchain
            {
                Version = $"0.{Version}.0",
                Archive = new ProofProfileArchive { Url = toolchain, Sha256 = Digest(ToolchainArchive), Bytes = ToolchainArchive.Length, Origins = origins },
                Tree = new ProofProfileTree { Files = tree.Entries.Count, Bytes = tree.Bytes, Longest = tree.Longest, Sha256 = tree.Sha256 }
            },
            Library = new ProofProfileLibrary
            {
                Id = $"lean-0.{Version}.0-mathlib-00000000",
                Archive = new ProofProfileArchive { Url = library, Sha256 = Digest(LibraryArchive), Bytes = LibraryArchive.Length, Origins = origins },
                Tree = new ProofProfileTree { Files = Manifest.Entries.Count, Bytes = Manifest.Bytes, Longest = Manifest.Longest, Sha256 = Manifest.Sha256 },
                Packed = PACKED,
                UnpackedBytes = 2 * Manifest.Bytes,
                Batch = 30
            },
            ModuleSha256 = Digest(Module),
            ModuleBytes = Module.Length,
            Git = git
        };
    }

    /// <summary>The pins of the profile as a server gives it.</summary>
    /// <param name="server">The server: it serves both archives.</param>
    /// <param name="git">The portable git; null: none is pinned, as on Linux and macOS.</param>
    /// <returns>The set.</returns>
    public ProofProfileSet Served(ProofProfileServer server, ProofProfileToolchain? git = null)
    {
        return Set(server.Serve($"toolchain-{Version}", new ProofProfileServerFile(ToolchainArchive)), server.Serve($"library-{Version}", new ProofProfileServerFile(LibraryArchive)), git);
    }

    /// <summary>A tar of plain files, as the tests want it.</summary>
    /// <param name="files">The files: name, bytes, mode.</param>
    /// <returns>The tar's bytes.</returns>
    public static byte[] Tar(IEnumerable<(string Name, byte[] Bytes, UnixFileMode Mode)> files)
    {
        using var stream = new MemoryStream();
        using (var tar = new TarWriter(stream, TarEntryFormat.Ustar, leaveOpen: true))
        {
            foreach (var (name, bytes, mode) in files)
                tar.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, name) { DataStream = new MemoryStream(bytes), Mode = mode, ModificationTime = DateTimeOffset.UnixEpoch });
        }

        return stream.ToArray();
    }

    /// <summary>Compresses bytes with zstd.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The frame.</returns>
    public static byte[] Compress(byte[] bytes)
    {
        using var compressor = new Compressor(3);
        return compressor.Wrap(bytes).ToArray();
    }

    /// <summary>The SHA-256 of bytes, in lower-case hex.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The digest.</returns>
    public static string Digest(byte[] bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    #endregion

    #region Tools

    /// <summary>The list the store makes of files, as this platform makes it: a program is one on Linux and macOS alone.</summary>
    private static ProofProfileList List(IEnumerable<(string Name, byte[] Bytes, UnixFileMode Mode)> files)
    {
        return new ProofProfileList(files.Select(file => new ProofProfileEntry(file.Name, file.Bytes.Length, Digest(file.Bytes),
            !OperatingSystem.IsWindows() && file.Mode.HasFlag(UnixFileMode.UserExecute) ? ProofProfileMark.Program : ProofProfileMark.None)));
    }

    private static List<(string Name, byte[] Bytes, UnixFileMode Mode)> Toolchain(int version, int filler)
    {
        const UnixFileMode PLAIN = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
        const UnixFileMode PROGRAM = PLAIN | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
        return
        [
            ("bin/lean", Text($"lean {version}"), PROGRAM),
            ("bin/lake", Text($"lake {version}"), PROGRAM),
            ("lib/lean/Init.olean", Filler(filler, version), PLAIN),
            ("lib/empty.txt", [], PLAIN),
            ("LICENSE", Text("a licence"), PLAIN)
        ];
    }

    private static List<(string Name, byte[] Bytes)> Library(int version, int filler)
    {
        var files = new List<(string Name, byte[] Bytes)>();
        for (var index = 0; index < PACKED; index++)
        {
            var folder = index % 10 == 0 ? ".lake/packages/batteries/.lake/build/lib/lean/Batteries" : ".lake/build/lib/lean/Mathlib";
            files.Add(($"{folder}/M{index}.olean", index == 0 ? Filler(filler, version + 100) : Text($"olean {index} of {version}")));
            files.Add(($"{folder}/M{index}.olean.private", Text($"private {index} of {version}")));
        }

        return files;
    }

    /// <summary>The library's archive: the manifest and the licence, and a packed file for each module with what Lean does not read beside what it does.</summary>
    private IEnumerable<(string Name, byte[] Bytes, UnixFileMode Mode)> PackedFiles(IEnumerable<(string Name, byte[] Bytes)> files)
    {
        yield return (ProofProfileLibrary.LICENCE, Text("Mathlib's licence"), 0);
        yield return (ProofProfileLibrary.NOTICES, Text("the notices"), 0);
        foreach (var module in files.Chunk(2).Select((parts, index) => (parts, index)))
        {
            var packed = module.parts.ToDictionary(file => file.Name, file => file.Bytes);
            packed[$".lake/build/ir/Mathlib/M{module.index}.c"] = Text("a file Lean does not read");
            packed[module.parts[0].Name + ".trace"] = Text("a trace");
            yield return ($"{ProofProfileLibrary.PACKED_FOLDER}{module.index:x16}{ProofProfileLibrary.PACKED_SUFFIX}", JsonSerializer.SerializeToUtf8Bytes(packed), 0);
        }

        yield return (ProofProfileLibrary.MANIFEST, Manifest.Encode(), 0);
    }

    private static byte[] Text(string text)
    {
        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>Bytes that do not compress, the same for a seed in every process.</summary>
    private static byte[] Filler(int count, int seed)
    {
        var bytes = new byte[count];
        var block = SHA256.HashData(BitConverter.GetBytes(seed));
        for (var at = 0; at < count; at += block.Length)
        {
            block = SHA256.HashData(block);
            block.AsSpan(0, Math.Min(block.Length, count - at)).CopyTo(bytes.AsSpan(at));
        }

        return bytes;
    }

    #endregion

    #region Properties

    /// <summary>The profile's version.</summary>
    public int Version { get; }

    /// <summary>The toolchain's files, without the top folder.</summary>
    public IReadOnlyList<(string Name, byte[] Bytes, UnixFileMode Mode)> ToolchainFiles { get; }

    /// <summary>The toolchain's archive.</summary>
    public byte[] ToolchainArchive { get; }

    /// <summary>The files of the library that Lean would read.</summary>
    public IReadOnlyList<(string Name, byte[] Bytes)> LibraryFiles { get; }

    /// <summary>The library's manifest.</summary>
    public ProofProfileList Manifest { get; }

    /// <summary>The library's archive.</summary>
    public byte[] LibraryArchive { get; }

    /// <summary>The controller's compiled module, as the stand-in of the toolchain builds it.</summary>
    public byte[] Module { get; }

    #endregion
}
