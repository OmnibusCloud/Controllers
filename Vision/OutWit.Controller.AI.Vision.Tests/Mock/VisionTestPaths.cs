using System.Xml.Linq;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// Where the tests read from and write to: the repository's files by their path from its root (Render's
/// fixtures are read where they are, never copied), and the folder the Python step of the build server
/// reads what the tests wrote for it (the COCO files for pycocotools, the archives for Render's checker).
/// </summary>
internal static class VisionTestPaths
{
    #region Constants

    /// <summary>The variable that names the folder the tests write the Python step's inputs into.</summary>
    public const string PYTHON_OUT_VARIABLE = "WITAI_VISION_PYTHON_OUT";

    /// <summary>Render's fixtures of the annotated batch.</summary>
    public const string RENDER_FIXTURES = "Render/OutWit.Controller.Render.Tests/Annotations/Fixtures";

    /// <summary>This project's fixtures of the annotations code.</summary>
    public const string FIXTURES = "Vision/OutWit.Controller.AI.Vision.Tests/Annotations/Fixtures";

    /// <summary>The golden documents.</summary>
    public const string GOLDEN = "Vision/OutWit.Controller.AI.Vision.Tests/Documents/Golden";

    #endregion

    #region Functions

    /// <summary>The repository's root: the folder of <c>OutWit.slnx</c> above the tests.</summary>
    /// <returns>Its path.</returns>
    public static string SolutionRoot()
    {
        var directory = TestContext.CurrentContext.TestDirectory;
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory, "OutWit.slnx")))
                return directory;

            directory = Path.GetDirectoryName(directory);
        }

        throw new InvalidOperationException("The solution root (OutWit.slnx) was not found above the test folder.");
    }

    /// <summary>The full path of a file of the repository.</summary>
    /// <param name="path">Its path from the root, with forward slashes.</param>
    /// <returns>The full path.</returns>
    public static string Of(string path)
    {
        return Path.Combine([SolutionRoot(), .. path.Split('/')]);
    }

    /// <summary>A file of the repository's bytes.</summary>
    /// <param name="path">Its path from the root, with forward slashes.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Read(string path)
    {
        return File.ReadAllBytes(Of(path));
    }

    /// <summary>A text file of the repository, with line feeds.</summary>
    /// <param name="path">Its path from the root, with forward slashes.</param>
    /// <returns>The text.</returns>
    public static string ReadText(string path)
    {
        return File.ReadAllText(Of(path)).Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    /// <summary>
    /// The version a project of the repository has now. The modules of a run are built from these projects, so this is the
    /// version the run has to name, whatever it is after the next release.
    /// </summary>
    /// <param name="folder">The project's folder from the root, named as the project is.</param>
    /// <returns>The version.</returns>
    public static string VersionOf(string folder)
    {
        var project = XDocument.Parse(ReadText($"{folder}/{folder[(folder.LastIndexOf('/') + 1)..]}.csproj"));

        return project.Descendants("Version").Single().Value;
    }

    /// <summary>
    /// The folder the Python step reads, made when the variable names one.
    /// </summary>
    /// <param name="part">The part of the folder for this test's files.</param>
    /// <returns>The folder; null when the variable is not set.</returns>
    public static string? PythonOut(string part)
    {
        var root = Environment.GetEnvironmentVariable(PYTHON_OUT_VARIABLE);
        if (string.IsNullOrEmpty(root))
            return null;

        var folder = Path.Combine(root, part);
        Directory.CreateDirectory(folder);
        return folder;
    }

    #endregion
}
