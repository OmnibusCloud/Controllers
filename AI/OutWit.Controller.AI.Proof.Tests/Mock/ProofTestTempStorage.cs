using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// A host's temp storage in a folder of the test's own, as a contributor's client has one: every
/// scope is a folder under its root. It shows the scopes that are still there.
/// </summary>
internal sealed class ProofTestTempStorage : IWitTempStorage
{
    #region Constructors

    /// <summary>Makes the storage in a folder.</summary>
    /// <param name="rootPath">The folder; made when missing.</param>
    public ProofTestTempStorage(string rootPath)
    {
        RootPath = rootPath;
        Directory.CreateDirectory(rootPath);
    }

    #endregion

    #region IWitTempStorage

    /// <inheritdoc />
    public string CreateScope(string label)
    {
        var path = Path.Combine(RootPath, label, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    /// <inheritdoc />
    public string CreateTempFile(string? extension = null)
    {
        return Path.Combine(RootPath, $"{Guid.NewGuid():N}{extension}");
    }

    /// <inheritdoc />
    public void DeleteScope(string scopePath)
    {
        if (Directory.Exists(scopePath))
            Directory.Delete(scopePath, recursive: true);
    }

    /// <inheritdoc />
    public void DeleteFile(string path)
    {
        if (File.Exists(path))
            File.Delete(path);
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public string RootPath { get; }

    /// <summary>The scopes that are still there: made, and not given back.</summary>
    public IReadOnlyList<string> Left => Directory.Exists(RootPath)
        ? [.. Directory.GetDirectories(RootPath, "proof-*").Where(folder => Path.GetFileName(folder) != Proof.Profile.ProofProfileRootTemp.NAME).SelectMany(Directory.GetDirectories)]
        : [];

    #endregion
}
