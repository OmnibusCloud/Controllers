using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The kinds of step a reader's recipe is made of, each as data: a program of the reader's machine or of a toolchain the
/// recipe unpacked, its arguments one an entry, and what it needs beside them in members of its own. A file is held to
/// its SHA-256 by <c>sha256sum -c</c>, and on macOS, which has no <c>sha256sum</c>, by <c>shasum -a 256 -c</c>: two steps
/// for the platforms apart. A file the recipe writes from the certificate is <c>printf '%s' text</c> with the file as
/// its standard output. A step of a toolchain runs its program by its path from the step's folder, so that the line
/// says which toolchain runs it.
/// </summary>
internal static class ProofReplayRecipeSteps
{
    #region Constants

    /// <summary>The program that holds files to their digests, everywhere but macOS.</summary>
    public const string SHA256SUM = "sha256sum";

    /// <summary>The program that holds files to their digests on macOS.</summary>
    public const string SHASUM = "shasum";

    /// <summary>The folder a toolchain is unpacked to, below the reader's folder, with its version after it.</summary>
    private const string TOOLCHAIN_FOLDER = "lean-";

    /// <summary>The platforms <c>sha256sum</c> holds files on.</summary>
    private static readonly IReadOnlyList<string> SHA256SUM_PLATFORMS = [ProofDocumentWords.WIN_X64, ProofDocumentWords.LINUX_X64];

    /// <summary>The platform <c>shasum</c> holds files on.</summary>
    private static readonly IReadOnlyList<string> SHASUM_PLATFORMS = [ProofDocumentWords.OSX_ARM64];

    #endregion

    #region Functions

    /// <summary>A step of a program of the reader's machine.</summary>
    /// <param name="program">The program, as the reader's path finds it.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <param name="inputs">The digests of the files it reads.</param>
    /// <returns>The step.</returns>
    public static ProofCertificateRecipeStepData Tool(string program, IEnumerable<string> arguments, IEnumerable<string>? inputs = null)
    {
        return new ProofCertificateRecipeStepData { Program = program, Arguments = [.. arguments], Inputs = [.. inputs ?? []] };
    }

    /// <summary>A step of a program of a toolchain the recipe unpacked, run in a folder below the reader's.</summary>
    /// <param name="lean">The toolchain's Lean version.</param>
    /// <param name="program">The program in the toolchain's <c>bin</c>.</param>
    /// <param name="folder">The folder it runs in, relative to the reader's; null: the reader's.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <param name="inputs">The digests of the files it reads.</param>
    /// <returns>The step.</returns>
    public static ProofCertificateRecipeStepData Toolchain(string lean, string program, string? folder, IEnumerable<string> arguments, IEnumerable<string>? inputs = null)
    {
        var up = string.Concat(Enumerable.Repeat("../", folder?.Split('/').Length ?? 0));
        return new ProofCertificateRecipeStepData
        {
            Program = $"{up}{Folder(lean)}/bin/{program}",
            Version = lean,
            Folder = folder,
            Arguments = [.. arguments],
            Inputs = [.. inputs ?? []]
        };
    }

    /// <summary>The steps that hold files to their digests: <c>sha256sum</c> where there is one, <c>shasum</c> on macOS.</summary>
    /// <param name="checks">The files and their digests, relative to the reader's folder.</param>
    /// <returns>The two steps.</returns>
    public static IEnumerable<ProofCertificateRecipeStepData> Checks(IReadOnlyList<ProofCertificateCheckData> checks)
    {
        yield return Check(SHA256SUM_PLATFORMS, checks);
        yield return Check(SHASUM_PLATFORMS, checks);
    }

    /// <summary>The step that holds files to their digests on one platform.</summary>
    /// <param name="platform">The platform.</param>
    /// <param name="checks">The files and their digests, relative to the reader's folder.</param>
    /// <returns>The step.</returns>
    public static ProofCertificateRecipeStepData CheckOn(string platform, IReadOnlyList<ProofCertificateCheckData> checks)
    {
        return Check(SHASUM_PLATFORMS.Contains(platform) ? SHASUM_PLATFORMS : [platform], checks);
    }

    /// <summary>One file and its digest.</summary>
    /// <param name="path">The file, relative to the reader's folder.</param>
    /// <param name="sha256">Its digest.</param>
    /// <returns>The check.</returns>
    public static ProofCertificateCheckData File(string path, string sha256)
    {
        return new ProofCertificateCheckData { Path = path, Sha256 = sha256 };
    }

    /// <summary>The step that writes a text the certificate holds into a file, byte for byte.</summary>
    /// <param name="path">The file, relative to the reader's folder.</param>
    /// <param name="text">The text.</param>
    /// <returns>The step.</returns>
    public static ProofCertificateRecipeStepData Write(string path, string text)
    {
        return new ProofCertificateRecipeStepData { Program = "printf", Arguments = ["%s", text], Output = path };
    }

    /// <summary>The folder a toolchain is unpacked to, below the reader's folder.</summary>
    /// <param name="lean">Its Lean version.</param>
    /// <returns>The folder.</returns>
    public static string Folder(string lean)
    {
        return TOOLCHAIN_FOLDER + lean;
    }

    /// <summary>A variable a step sets.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The variable.</returns>
    public static ProofCertificateVariableData Variable(string name, string value)
    {
        return new ProofCertificateVariableData { Name = name, Value = value };
    }

    #endregion

    #region Tools

    private static ProofCertificateRecipeStepData Check(IReadOnlyList<string> platforms, IReadOnlyList<ProofCertificateCheckData> checks)
    {
        var shasum = SHASUM_PLATFORMS.SequenceEqual(platforms);
        return new ProofCertificateRecipeStepData
        {
            Program = shasum ? SHASUM : SHA256SUM,
            Arguments = shasum ? ["-a", "256", "-c"] : ["-c"],
            Platforms = [.. platforms],
            Checks = [.. checks.Select(check => check.Clone())]
        };
    }

    #endregion
}
