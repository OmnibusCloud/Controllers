using System.IO.Compression;
using System.Text;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// A small portable git the tests prepare in place of the real one: a zip of a few files and no top folder, as MinGit's
/// is, and the pins that name it.
/// </summary>
internal sealed class ProofProfileGitSample
{
    #region Constants

    /// <summary>What the program of the sample holds.</summary>
    public const string PROGRAM = "a git that runs the one beside it";

    #endregion

    #region Constructors

    /// <summary>Makes the zip.</summary>
    public ProofProfileGitSample()
    {
        Archive = Zip(Files.Select(file => (file.Name, Encoding.UTF8.GetBytes(file.Text))));
    }

    #endregion

    #region Functions

    /// <summary>The pins of the sample as a server gives it.</summary>
    /// <param name="server">The server: it serves the zip.</param>
    /// <param name="archive">The bytes it serves; null: the sample's own.</param>
    /// <param name="mostFiles">How many files are pinned; null: as many as there are.</param>
    /// <returns>The pins; the archive's digest is that of the bytes served.</returns>
    public ProofProfileToolchain Served(ProofProfileServer server, byte[]? archive = null, int? mostFiles = null)
    {
        var bytes = archive ?? Archive;
        var list = new ProofProfileList(Files.Select(file =>
        {
            var text = Encoding.UTF8.GetBytes(file.Text);
            return new ProofProfileEntry(file.Name, text.Length, ProofProfileSample.Digest(text));
        }));
        return new ProofProfileToolchain
        {
            Version = "2.0.0.windows.1",
            Archive = new ProofProfileArchive
            {
                Url = server.Serve("git", new ProofProfileServerFile(bytes)), Sha256 = ProofProfileSample.Digest(bytes), Bytes = bytes.Length, Origins = new ProofProfileOrigins([], loopback: true)
            },
            Tree = new ProofProfileTree { Files = mostFiles ?? list.Entries.Count, Bytes = list.Bytes, Longest = list.Longest, Sha256 = list.Sha256 }
        };
    }

    /// <summary>A zip of plain files and of the folders named with a slash at their end.</summary>
    /// <param name="entries">The entries, in their order.</param>
    /// <returns>The zip's bytes.</returns>
    public static byte[] Zip(IEnumerable<(string Name, byte[] Bytes)> entries)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, bytes) in entries)
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(bytes);
            }
        }

        return stream.ToArray();
    }

    #endregion

    #region Properties

    /// <summary>The files.</summary>
    public IReadOnlyList<(string Name, string Text)> Files { get; } =
    [
        (ProofProfilePartGit.PROGRAM, PROGRAM), ("ucrt64/bin/git.exe", "the git itself"), ("etc/gitconfig", "[include] path = the machine's"), ("LICENSE.txt", "GPL-2.0")
    ];

    /// <summary>The zip.</summary>
    public byte[] Archive { get; }

    #endregion
}
