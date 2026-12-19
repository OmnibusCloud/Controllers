using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The read-eval-print loop a pooled process runs (<see cref="ProofProfileLoopSource"/>), built as every
/// program of the controller is (<see cref="ProofProfilePartProgram"/>).
/// </summary>
internal sealed class ProofProfilePartLoop : ProofProfilePartProgram
{
    #region Constants

    /// <summary>The way the program is built: another way is another number.</summary>
    public const int FORM = 1;

    private const long BUILD_ROOM = 2L << 30;
    private const long HELD_ROOM = 512L << 20;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the part.
    /// </summary>
    /// <param name="toolchain">The toolchain it is built with.</param>
    public ProofProfilePartLoop(ProofProfileToolchain toolchain)
        : base(toolchain, $"proof-loop/{FORM}", Program, "the read-eval-print loop")
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public override ProofProfileNeed Need(Func<ProofProfileArchive, long> there)
    {
        return new ProofProfileNeed(0, BUILD_ROOM, HELD_ROOM);
    }

    /// <inheritdoc />
    protected override ProofProfileToolRun Build(IProofProfileTools tools, ProofLeanSetup toolchain, string source, string home, string program, CancellationToken token)
    {
        return tools.BuildLoop(toolchain, source, home, program, token);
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
    protected override ProofProfileSource Source => ProofProfileLoopSource.Source;

    #endregion
}
