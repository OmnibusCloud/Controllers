using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The program that runs the comparator's statement check and axiom audit alone, without its kernels
/// (<c>StatementCheck/ProofStatementCheck.lean</c> says what it is): the controller's own, built with the pinned
/// toolchain as every program of the controller is (<see cref="ProofProfilePartProgram"/>). Its code is a reader
/// of the comparator's configuration and one call of the toolchain's <c>Lake.Check.verifyMatch.verifyCompare</c>;
/// nothing of the comparator's logic is in it. It judges exports of any Lean the pinned comparator reads, so it
/// is built with the pinned toolchain alone, whatever the revision of the export.
/// </summary>
internal sealed class ProofProfilePartStatementCheck : ProofProfilePartProgram
{
    #region Constants

    /// <summary>The way the program is built: another way is another number.</summary>
    public const int FORM = 1;

    /// <summary>The name <c>lake</c> knows the program by, and its file's name without an extension.</summary>
    public const string NAME = "proofstatementcheck";

    private const string RESOURCES = "OutWit.Controller.AI.Proof.Profile.StatementCheck/";
    private const long BUILD_ROOM = 1L << 30;
    private const long HELD_ROOM = 512L << 20;

    private static readonly ProofProfileSource SOURCE = new(RESOURCES);

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the part.
    /// </summary>
    /// <param name="toolchain">The toolchain it is built with: the pinned one.</param>
    public ProofProfilePartStatementCheck(ProofProfileToolchain toolchain)
        : base(toolchain, $"proof-statement-check/{FORM}", Program, "the program of the statement check")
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
        return tools.BuildStatementCheck(toolchain, source, home, program, token);
    }

    #endregion

    #region Properties

    /// <summary>The program's file name.</summary>
    public static string Program => OperatingSystem.IsWindows() ? NAME + ".exe" : NAME;

    /// <summary>The program's sources, as the assembly carries them.</summary>
    public static ProofProfileSource Sources => SOURCE;

    /// <inheritdoc />
    public override ProofProfilePartKind Kind => ProofProfilePartKind.StatementCheck;

    /// <inheritdoc />
    public override string Id => NAME;

    /// <inheritdoc />
    protected override ProofProfileSource Source => SOURCE;

    #endregion
}
