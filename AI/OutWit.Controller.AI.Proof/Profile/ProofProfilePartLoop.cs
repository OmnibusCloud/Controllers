using System.Security.Cryptography;
using System.Text;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The read-eval-print loop a pooled process runs, built with the toolchain's own <c>lake</c> from the
/// sources the assembly carries (<see cref="ProofProfileLoopSource"/>): without the network, without
/// git, and with nothing of the machine's environment. The program is another one on every platform
/// and is not pinned; it is built once and kept with the digest it had then, and built again when
/// the toolchain, the sources or the way it is built are others.
/// </summary>
internal sealed class ProofProfilePartLoop : ProofProfilePart
{
    #region Constants

    /// <summary>The way the program is built: another way is another number.</summary>
    public const int FORM = 1;

    private const string SOURCE = "source";
    private const string HOME = "home";
    private const long BUILD_ROOM = 2L << 30;
    private const long HELD_ROOM = 512L << 20;

    #endregion

    #region Fields

    private readonly string m_key;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the part.
    /// </summary>
    /// <param name="toolchain">The toolchain it is built with.</param>
    public ProofProfilePartLoop(ProofProfileToolchain toolchain)
    {
        ArgumentNullException.ThrowIfNull(toolchain);

        var inputs = $"proof-loop/{FORM}\n{toolchain.Tree.Sha256}\n{ProofProfileLoopSource.List.Sha256}\n";
        m_key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(inputs)));
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public override Task<ProofProfileList> MakeAsync(ProofProfileMaking making, CancellationToken token)
    {
        var toolchain = making.Toolchain ?? throw new InvalidOperationException("The loop is built with a toolchain.");
        making.Begin(this, ProofProfileStage.Build);
        var source = Path.Combine(making.Staged, SOURCE);
        var home = Path.Combine(making.Staged, HOME);
        Directory.CreateDirectory(home);
        ProofProfileLoopSource.Write(source);
        var run = making.Tools.BuildLoop(toolchain, source, home, Path.Combine(making.Files, Program), token);
        if (!run.Succeeded)
            throw new ProofProfileException(ProofProfileFault.Program, "the read-eval-print loop could not be built: " + run.Failure);

        foreach (var folder in new[] { source, home })
        {
            if (!ProofProfileRemoval.Remove(making.Store.Folder, folder))
                throw new ProofProfileException(ProofProfileFault.Files, "what the build of the read-eval-print loop left could not be removed");
        }

        var list = ProofProfileList.Of(making.Files, null, token);
        if (list.Entries.Count != 1 || list.Bytes == 0)
            throw new ProofProfileException(ProofProfileFault.Contents, "the build of the read-eval-print loop gave no program");

        making.Report.Add(new ProofProfileStepReport { Part = Kind, Stage = ProofProfileStage.Build, Seconds = run.Seconds, Bytes = list.Bytes, Files = 1, PeakMemory = run.PeakMemory });
        return Task.FromResult(list);
    }

    /// <inheritdoc />
    public override ProofProfileNeed Need(Func<ProofProfileArchive, long> there)
    {
        return new ProofProfileNeed(0, BUILD_ROOM, HELD_ROOM);
    }

    /// <inheritdoc />
    public override string? Judge(ProofProfileHeld held)
    {
        // One file: read whole every time it is used.
        return ProofProfileList.Of(held.Files, null, CancellationToken.None).Sha256 == held.List.Sha256 ? null : "the program is not the one that was built";
    }

    #endregion

    #region Properties

    /// <summary>The program's file name.</summary>
    public static string Program => OperatingSystem.IsWindows() ? ProofProfileLoopSource.PROGRAM + ".exe" : ProofProfileLoopSource.PROGRAM;

    /// <inheritdoc />
    public override ProofProfilePartKind Kind => ProofProfilePartKind.Loop;

    /// <inheritdoc />
    public override string Id => ProofProfileLoopSource.PROGRAM + " " + ProofProfileLoopSource.TAG;

    /// <inheritdoc />
    public override string Key => m_key;

    /// <inheritdoc />
    public override int Longest => Program.Length;

    #endregion
}
