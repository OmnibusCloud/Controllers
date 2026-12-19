using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// The controller's own Lean module (<see cref="ProofLangPrelude.MODULE"/>): its source, which
/// the assembly carries, and its build with a toolchain. It imports Lean alone, so one build
/// serves every profile of a toolchain; a node builds it once a toolchain, in seconds, with
/// nothing but the toolchain. The compiled module is the same bytes on every platform.
/// </summary>
internal static class ProofLeanPrelude
{
    #region Constants

    /// <summary>The name of the source in the assembly.</summary>
    public const string RESOURCE = "OutWit.Controller.AI.Proof.Lean.WitProof.lean";

    /// <summary>The wall-clock cap of the build.</summary>
    public static readonly TimeSpan BUILD_CAP = TimeSpan.FromMinutes(5);

    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false);

    #endregion

    #region Functions

    /// <summary>
    /// The module's source, as the assembly carries it.
    /// </summary>
    /// <returns>The text.</returns>
    /// <exception cref="InvalidOperationException">The assembly carries no source.</exception>
    public static string Source()
    {
        using var stream = typeof(ProofLeanPrelude).Assembly.GetManifestResourceStream(RESOURCE)
            ?? throw new InvalidOperationException("The assembly carries no source of the controller's Lean module.");
        using var reader = new StreamReader(stream, UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Builds the module into a folder: its source is written there and compiled by the
    /// toolchain's <c>lean</c>, which writes the compiled module beside it.
    /// </summary>
    /// <param name="setup">The toolchain (its search path is not used: the module needs none).</param>
    /// <param name="folder">The folder; Lean finds the module there when the folder is on its search path.</param>
    /// <param name="token">Cancels the build.</param>
    /// <returns>Whether it was built, the compiled module's SHA-256, and what Lean said.</returns>
    /// <exception cref="ArgumentNullException">The setup or the folder is null.</exception>
    /// <exception cref="IOException">The source could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder may not be written.</exception>
    public static ProofLeanPreludeBuild Build(ProofLeanSetup setup, string folder, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(folder);

        Directory.CreateDirectory(folder);
        var source = ProofLangPrelude.MODULE + ".lean";
        var compiled = Path.Combine(folder, ProofLangPrelude.MODULE + ".olean");
        File.WriteAllText(Path.Combine(folder, source), Source(), UTF8);
        try
        {
            File.Delete(compiled);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A Lean process that still runs maps the module built before: it is not built again under it.
            return new ProofLeanPreludeBuild { Built = false, Said = "The compiled module in the folder is in use: " + exception.Message };
        }

        var lines = new ProofLeanPreludeLines();
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = setup.Lean,
            Arguments = ["-o", ProofLangPrelude.MODULE + ".olean", source],
            Folder = folder,
            Environment = ProofLeanEnvironment.For(new ProofLeanSetup { Root = setup.Root }, folder, ""),
            WallCap = BUILD_CAP
        }, lines, token);

        var built = process.Ending == ProofProcessEnding.Exited && process.ExitCode == 0 && File.Exists(compiled);
        return new ProofLeanPreludeBuild
        {
            Built = built,
            Compiled = built ? compiled : "",
            Sha256 = built ? Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(compiled))) : "",
            Seconds = process.Seconds,
            PeakMemory = process.PeakMemory,
            Said = lines.Text + process.ErrorTail
        };
    }

    #endregion
}
