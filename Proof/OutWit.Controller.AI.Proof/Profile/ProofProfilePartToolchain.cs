using System.Formats.Tar;
using OutWit.Controller.AI.Proof.Model.Export;
using ZstdSharp;
using ZstdSharp.Unsafe;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The official Lean release of the machine's platform: fetched from the release itself, its archive
/// held to the SHA-256 and the size GitHub states for it, unpacked without its top folder, and
/// every unpacked file read again and the list of them all held to the pinned one
/// (<see cref="ProofProfileToolchain.Tree"/>), which the build server made from the same archive with
/// another reader.
/// </summary>
internal sealed class ProofProfilePartToolchain : ProofProfilePart
{
    #region Constants

    private const int BUFFER = 1 << 20;

    #endregion

    #region Fields

    private readonly ProofProfileToolchain m_toolchain;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the part.
    /// </summary>
    /// <param name="toolchain">The toolchain's pins.</param>
    public ProofProfilePartToolchain(ProofProfileToolchain toolchain)
    {
        ArgumentNullException.ThrowIfNull(toolchain);

        m_toolchain = toolchain;
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public override async Task<ProofProfileList> MakeAsync(ProofProfileMaking making, CancellationToken token)
    {
        var archive = await making.FetchAsync(this, token).ConfigureAwait(false);
        Unpack(this, archive, making, m_toolchain.Tree.Files, m_toolchain.Tree.Bytes, token);
        var list = making.Verify(this, m_toolchain.Tree.Bytes, token);
        if (list.Sha256 != m_toolchain.Tree.Sha256)
        {
            throw new ProofProfileException(ProofProfileFault.Contents,
                $"the unpacked toolchain is not the pinned one: {list.Entries.Count} files of {list.Bytes} bytes, whose list has the SHA-256 {list.Sha256}; "
                + $"pinned are {m_toolchain.Tree.Files} files of {m_toolchain.Tree.Bytes} bytes and {m_toolchain.Tree.Sha256}");
        }

        return list;
    }

    /// <inheritdoc />
    public override ProofProfileNeed Need(Func<ProofProfileArchive, long> there)
    {
        var files = m_toolchain.Tree.Bytes + m_toolchain.Tree.Files * ProofProfileNeed.FILE;
        return new ProofProfileNeed(Math.Max(0, m_toolchain.Archive.Bytes - there(m_toolchain.Archive)), files, files);
    }

    /// <inheritdoc />
    public override string? Judge(ProofProfileHeld held)
    {
        return held.List.Sha256 == Key ? null : "its list of files is not the pinned one";
    }

    /// <summary>
    /// Unpacks an official Lean release into a part's folder: a tar compressed with zstd, everything under one top
    /// folder, which is left out.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="archive">The archive's file, held to its pinned SHA-256.</param>
    /// <param name="making">Where, and who hears of it.</param>
    /// <param name="files">The most files it may hold.</param>
    /// <param name="bytes">The most bytes its files may have.</param>
    /// <param name="token">Cancels the unpacking.</param>
    /// <exception cref="ProofProfileException">The archive cannot be unpacked.</exception>
    /// <exception cref="OperationCanceledException">The unpacking was cancelled.</exception>
    public static void Unpack(ProofProfilePart part, string archive, ProofProfileMaking making, long files, long bytes, CancellationToken token)
    {
        var clock = making.Begin(part, ProofProfileStage.Unpack);
        var unpacker = new ProofProfileUnpacker(making.Files, top: true, files, bytes);
        try
        {
            using var file = new FileStream(archive, FileMode.Open, FileAccess.Read, FileShare.Read, BUFFER, FileOptions.SequentialScan);
            using var decoder = new DecompressionStream(file, BUFFER, checkEndOfStream: true, leaveOpen: true);
            decoder.SetParameter(ZSTD_dParameter.ZSTD_d_windowLogMax, ProofExportLimits.ZSTD_WINDOW_LOG);
            using var buffered = new BufferedStream(decoder, BUFFER);
            using var tar = new TarReader(buffered, leaveOpen: true);
            while (tar.GetNextEntry() is { } entry)
            {
                unpacker.Take(entry, token);
                making.Show(part, ProofProfileStage.Unpack, unpacker.Bytes, bytes);
            }

            unpacker.Finish();
        }
        catch (Exception exception) when (ProofProfilePartLibrary.IsDamage(exception))
        {
            throw new ProofProfileException(ProofProfileFault.Archive, $"the toolchain's archive cannot be read to its end ({exception.GetType().Name})", exception);
        }

        making.Report.Add(new ProofProfileStepReport { Part = part.Kind, Stage = ProofProfileStage.Unpack, Seconds = clock.Elapsed.TotalSeconds, Bytes = unpacker.Bytes, Files = unpacker.Files });
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public override ProofProfilePartKind Kind => ProofProfilePartKind.Toolchain;

    /// <inheritdoc />
    public override string Id => m_toolchain.Version;

    /// <inheritdoc />
    public override string Key => m_toolchain.Tree.Sha256;

    /// <inheritdoc />
    public override int Longest => m_toolchain.Tree.Longest;

    /// <inheritdoc />
    public override ProofProfileArchive Archive => m_toolchain.Archive;

    #endregion
}
