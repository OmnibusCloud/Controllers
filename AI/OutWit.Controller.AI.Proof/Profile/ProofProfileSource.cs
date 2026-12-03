using System.Security.Cryptography;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The sources of a program the assembly carries as they are, which a node builds with the toolchain:
/// without the network and without git.
/// </summary>
internal sealed class ProofProfileSource
{
    #region Fields

    private readonly SortedDictionary<string, string> m_resources;
    private readonly Lazy<ProofProfileList> m_list;

    #endregion

    #region Constructors

    /// <summary>
    /// Finds the sources in the assembly.
    /// </summary>
    /// <param name="prefix">How the names of the files begin there.</param>
    public ProofProfileSource(string prefix)
    {
        ArgumentException.ThrowIfNullOrEmpty(prefix);

        // The machine that built the assembly set the folders apart its own way.
        m_resources = new SortedDictionary<string, string>(typeof(ProofProfileSource).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .ToDictionary(name => name[prefix.Length..].Replace('\\', '/'), name => name), StringComparer.Ordinal);
        m_list = new Lazy<ProofProfileList>(() => new ProofProfileList(Names().Select(name =>
        {
            var bytes = Read(name);
            return new ProofProfileEntry(name, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)));
        })));
    }

    #endregion

    #region Functions

    /// <summary>The names of the files, with forward slashes, in their order.</summary>
    /// <returns>The names.</returns>
    public IReadOnlyList<string> Names()
    {
        return [.. m_resources.Keys];
    }

    /// <summary>A file's bytes.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The bytes.</returns>
    /// <exception cref="InvalidOperationException">The assembly carries no such file.</exception>
    public byte[] Read(string name)
    {
        using var stream = m_resources.TryGetValue(name, out var resource) ? typeof(ProofProfileSource).Assembly.GetManifestResourceStream(resource) : null;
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
    public void Write(string folder)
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
    public ProofProfileList List => m_list.Value;

    #endregion
}
