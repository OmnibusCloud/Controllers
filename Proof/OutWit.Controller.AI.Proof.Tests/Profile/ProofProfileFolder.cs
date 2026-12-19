using System.Security.Cryptography;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// A folder of a test's own under the temporary folder, removed with the test.
/// </summary>
internal sealed class ProofProfileFolder : IDisposable
{
    #region Constructors

    /// <summary>Makes the folder.</summary>
    public ProofProfileFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "proof-profile-" + RandomNumberGenerator.GetHexString(8, lowercase: true));
        Directory.CreateDirectory(Path);
    }

    #endregion

    #region Functions

    /// <summary>A path below the folder.</summary>
    /// <param name="parts">Its parts.</param>
    /// <returns>The path.</returns>
    public string In(params string[] parts)
    {
        return System.IO.Path.Combine([Path, .. parts]);
    }

    /// <summary>Writes a text below the folder, with the folders above it.</summary>
    /// <param name="name">The file's name, with forward slashes.</param>
    /// <param name="text">The text.</param>
    /// <returns>The file's path.</returns>
    public string Write(string name, string text)
    {
        var path = In(name.Split('/'));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>Makes a link to a folder: a symbolic one on Linux and macOS, a junction on Windows (where a symbolic one needs a right a user may not have).</summary>
    /// <param name="link">The link's path.</param>
    /// <param name="target">The folder it leads to.</param>
    public static void LinkFolder(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }

        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            ["/d", "/c", "mklink", "/J", link, target]) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        process.WaitForExit();
        Assert.That(process.ExitCode, Is.Zero, "the junction was made");
    }

    /// <summary>Removes the folder, links in it as links.</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    #endregion

    #region Properties

    /// <summary>The folder's path.</summary>
    public string Path { get; }

    #endregion
}
