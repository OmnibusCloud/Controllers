using System.IO.Compression;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The portable git of Windows (MinGit), for a machine that has none: fetched from its publisher's own release, the
/// archive held to the pinned SHA-256 and size, unpacked into the store and every unpacked file read again and held
/// to the pinned list, as Lean's toolchain is (<see cref="ProofProfilePartToolchain"/>). Nothing is installed, no path
/// of the machine's is changed, and nothing but the making of a replay profile runs it.
/// </summary>
internal sealed class ProofProfilePartGit : ProofProfilePart
{
    #region Constants

    /// <summary>The program below the part's files that other programs start: it finds the rest of its folder itself.</summary>
    public const string PROGRAM = "cmd/git.exe";

    private const int BUFFER = 1 << 20;

    #endregion

    #region Fields

    private readonly ProofProfileToolchain m_git;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the part.
    /// </summary>
    /// <param name="git">The release's pins.</param>
    public ProofProfilePartGit(ProofProfileToolchain git)
    {
        ArgumentNullException.ThrowIfNull(git);

        m_git = git;
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public override async Task<ProofProfileList> MakeAsync(ProofProfileMaking making, CancellationToken token)
    {
        var archive = await making.FetchAsync(this, token).ConfigureAwait(false);
        Unpack(archive, making, token);
        var list = making.Verify(this, m_git.Tree.Bytes, token);
        if (list.Sha256 != m_git.Tree.Sha256)
        {
            throw new ProofProfileException(ProofProfileFault.Contents,
                $"the unpacked git is not the pinned one: {list.Entries.Count} files of {list.Bytes} bytes, whose list has the SHA-256 {list.Sha256}; "
                + $"pinned are {m_git.Tree.Files} files of {m_git.Tree.Bytes} bytes and {m_git.Tree.Sha256}");
        }

        return list;
    }

    /// <inheritdoc />
    public override ProofProfileNeed Need(Func<ProofProfileArchive, long> there)
    {
        var files = m_git.Tree.Bytes + m_git.Tree.Files * ProofProfileNeed.FILE;
        return new ProofProfileNeed(Math.Max(0, m_git.Archive.Bytes - there(m_git.Archive)), files, files);
    }

    /// <inheritdoc />
    public override string? Judge(ProofProfileHeld held)
    {
        return held.List.Sha256 == Key ? null : "its list of files is not the pinned one";
    }

    #endregion

    #region Tools

    private void Unpack(string archive, ProofProfileMaking making, CancellationToken token)
    {
        var clock = making.Begin(this, ProofProfileStage.Unpack);
        var unpacker = new ProofProfileUnpacker(making.Files, top: false, m_git.Tree.Files, m_git.Tree.Bytes);
        try
        {
            using var file = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.Read, BUFFER);
            using var zip = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
            foreach (var entry in zip.Entries)
            {
                unpacker.Take(entry, token);
                making.Show(this, ProofProfileStage.Unpack, unpacker.Bytes, m_git.Tree.Bytes);
            }
        }
        catch (Exception exception) when (ProofProfilePartLibrary.IsDamage(exception))
        {
            throw new ProofProfileException(ProofProfileFault.Archive, $"git's archive cannot be read to its end ({exception.GetType().Name})", exception);
        }

        making.Report.Add(new ProofProfileStepReport { Part = Kind, Stage = ProofProfileStage.Unpack, Seconds = clock.Elapsed.TotalSeconds, Bytes = unpacker.Bytes, Files = unpacker.Files });
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public override ProofProfilePartKind Kind => ProofProfilePartKind.Git;

    /// <inheritdoc />
    public override string Id => m_git.Version;

    /// <inheritdoc />
    public override string Key => m_git.Tree.Sha256;

    /// <inheritdoc />
    public override int Longest => m_git.Tree.Longest;

    /// <inheritdoc />
    public override ProofProfileArchive Archive => m_git.Archive;

    #endregion
}
