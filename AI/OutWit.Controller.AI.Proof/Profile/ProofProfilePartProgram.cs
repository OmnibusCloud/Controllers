using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// A program built with the toolchain's own <c>lake</c> from sources the assembly carries: without the
/// network, without git, and with nothing of the machine's environment. The program is another one on
/// every platform and is not pinned; it is built once and kept with the digest it had then, and built
/// again when the toolchain, the sources or the way it is built are others.
/// </summary>
internal abstract class ProofProfilePartProgram : ProofProfilePart
{
    #region Constants

    private const string SOURCE = "source";
    private const string HOME = "home";

    #endregion

    #region Fields

    private readonly string m_key;
    private readonly string m_file;
    private readonly string m_what;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the part.
    /// </summary>
    /// <param name="toolchain">The toolchain it is built with.</param>
    /// <param name="form">What is built and the way it is built: another way is another text.</param>
    /// <param name="file">The program's file name.</param>
    /// <param name="what">The program in words, for a failure.</param>
    protected ProofProfilePartProgram(ProofProfileToolchain toolchain, string form, string file, string what)
    {
        ArgumentNullException.ThrowIfNull(toolchain);

        m_file = file;
        m_what = what;
        Toolchain = toolchain.Tree.Sha256;
        m_key = KeyOf(form);
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public override Task<ProofProfileList> MakeAsync(ProofProfileMaking making, CancellationToken token)
    {
        var toolchain = making.Toolchain ?? throw new InvalidOperationException("The program is built with a toolchain.");
        making.Begin(this, ProofProfileStage.Build);
        var source = Path.Combine(making.Staged, SOURCE);
        var home = Path.Combine(making.Staged, HOME);
        Directory.CreateDirectory(home);
        Source.Write(source);
        var run = Build(making.Tools, toolchain, source, home, Path.Combine(making.Files, m_file), token);
        if (!run.Succeeded)
            throw new ProofProfileException(ProofProfileFault.Program, m_what + " could not be built: " + run.Failure);

        making.Clear(source, token);
        making.Clear(home, token);
        var list = ProofProfileList.Of(making.Files, null, token);
        if (list.Entries.Count != 1 || list.Bytes == 0)
            throw new ProofProfileException(ProofProfileFault.Contents, "the build of " + m_what + " gave no program");

        making.Report.Add(new ProofProfileStepReport { Part = Kind, Stage = ProofProfileStage.Build, Seconds = run.Seconds, Bytes = list.Bytes, Files = 1, PeakMemory = run.PeakMemory });
        return Task.FromResult(list);
    }

    /// <inheritdoc />
    public override string? Judge(ProofProfileHeld held)
    {
        // One file: read whole every time it is used.
        return ProofProfileList.Of(held.Files, null, CancellationToken.None).Sha256 == held.List.Sha256 ? null : "the program is not the one that was built";
    }

    /// <summary>Builds the program.</summary>
    /// <param name="tools">The toolchain's programs.</param>
    /// <param name="toolchain">The toolchain.</param>
    /// <param name="source">The folder of the sources; the build writes into it.</param>
    /// <param name="home">A folder of the build's own.</param>
    /// <param name="program">Where the built program goes.</param>
    /// <param name="token">Ends the build.</param>
    /// <returns>How it went.</returns>
    protected abstract ProofProfileToolRun Build(IProofProfileTools tools, ProofLeanSetup toolchain, string source, string home, string program, CancellationToken token);

    #endregion

    #region Tools

    private string KeyOf(string form)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{form}\n{Toolchain}\n{Source.List.Sha256}\n")));
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public override string Key => m_key;

    /// <inheritdoc />
    public override int Longest => m_file.Length;

    /// <summary>The program's sources.</summary>
    protected abstract ProofProfileSource Source { get; }

    /// <summary>The toolchain the program is built with, by the SHA-256 of its list.</summary>
    protected string Toolchain { get; }

    #endregion
}
