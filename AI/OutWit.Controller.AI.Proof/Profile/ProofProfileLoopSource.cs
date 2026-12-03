using System.Security.Cryptography;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The sources of the read-eval-print loop a pooled process runs, the program of the Lean community
/// (<c>leanprover-community/repl</c>, Apache-2.0): every file the program is built from, as the
/// repository has it at the pinned commit, and its licence. The assembly carries them, so a node
/// builds the loop without the network and without git. The program's own tests, its readme and the
/// settings of editors and build servers are not among them.
/// </summary>
internal static class ProofProfileLoopSource
{
    #region Constants

    /// <summary>Where the sources are from.</summary>
    public const string REPOSITORY = "https://github.com/leanprover-community/repl";

    /// <summary>The tag made for the profile's Lean.</summary>
    public const string TAG = "v4.36.0";

    /// <summary>The tag's commit.</summary>
    public const string COMMIT = "1b9fdf8ab81e52ba8651207c07e405129de2ffbe";

    /// <summary>The name <c>lake</c> knows the program by.</summary>
    public const string PROGRAM = "repl";

    /// <summary>How the names of the sources in the assembly begin.</summary>
    public const string RESOURCES = "OutWit.Controller.AI.Proof.Profile.Repl/";

    #endregion

    #region Fields

    // The machine that built the assembly set the folders apart its own way.
    private static readonly SortedDictionary<string, string> RESOURCE_NAMES = new(typeof(ProofProfileLoopSource).Assembly.GetManifestResourceNames()
        .Where(name => name.StartsWith(RESOURCES, StringComparison.Ordinal))
        .ToDictionary(name => name[RESOURCES.Length..].Replace('\\', '/'), name => name), StringComparer.Ordinal);

    private static readonly Lazy<ProofProfileList> LIST = new(() => new ProofProfileList(Names().Select(name =>
    {
        var bytes = Read(name);
        return new ProofProfileEntry(name, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    })));

    #endregion

    #region Functions

    /// <summary>The names of the files, with forward slashes, in their order.</summary>
    /// <returns>The names.</returns>
    public static IReadOnlyList<string> Names()
    {
        return [.. RESOURCE_NAMES.Keys];
    }

    /// <summary>A file's bytes.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The bytes.</returns>
    /// <exception cref="InvalidOperationException">The assembly carries no such file.</exception>
    public static byte[] Read(string name)
    {
        using var stream = RESOURCE_NAMES.TryGetValue(name, out var resource) ? typeof(ProofProfileLoopSource).Assembly.GetManifestResourceStream(resource) : null;
        if (stream == null)
            throw new InvalidOperationException("The assembly does not carry the source " + name);

        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>Writes the sources into a folder.</summary>
    /// <param name="folder">The folder.</param>
    /// <exception cref="IOException">A file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder may not be written.</exception>
    public static void Write(string folder)
    {
        foreach (var name in Names())
        {
            var path = ProofProfilePaths.Of(folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, Read(name));
        }
    }

    #endregion

    #region Properties

    /// <summary>The list of the files; its SHA-256 stands for the sources.</summary>
    public static ProofProfileList List => LIST.Value;

    #endregion
}
