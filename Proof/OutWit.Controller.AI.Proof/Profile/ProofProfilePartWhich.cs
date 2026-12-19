using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The program <c>which</c> the toolchain's comparator asks before and while it judges two exports:
/// the controller's own (<c>Which/Which.lean</c> says what it is asked and what it answers), so that a
/// confirmation depends on nothing a machine's user installed and works where no such program is
/// (Windows). Judging two exports the comparator runs no other program from its path: it asks
/// <c>which</c> for <c>git</c> and <c>env</c> and runs neither.
/// </summary>
internal sealed class ProofProfilePartWhich : ProofProfilePartProgram
{
    #region Constants

    /// <summary>The way the program is built: another way is another number.</summary>
    public const int FORM = 1;

    /// <summary>The name the comparator runs the program by, and <c>lake</c> knows it by.</summary>
    public const string NAME = "which";

    private const string RESOURCES = "OutWit.Controller.AI.Proof.Profile.Which/";
    private const long BUILD_ROOM = 256L << 20;
    private const long HELD_ROOM = 64L << 20;

    private static readonly ProofProfileSource SOURCE = new(RESOURCES);

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the part.
    /// </summary>
    /// <param name="toolchain">The toolchain it is built with.</param>
    public ProofProfilePartWhich(ProofProfileToolchain toolchain)
        : base(toolchain, $"proof-which/{FORM}", Program, "the program the comparator asks")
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
        return tools.BuildWhich(toolchain, source, home, program, token);
    }

    #endregion

    #region Properties

    /// <summary>The program's file name.</summary>
    public static string Program => OperatingSystem.IsWindows() ? NAME + ".exe" : NAME;

    /// <inheritdoc />
    public override ProofProfilePartKind Kind => ProofProfilePartKind.Which;

    /// <inheritdoc />
    public override string Id => NAME;

    /// <inheritdoc />
    protected override ProofProfileSource Source => SOURCE;

    #endregion
}
