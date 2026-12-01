namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The texts the tests of the categories Golden and Sources read, which are never committed:
/// the committed list of the golden items (<c>Lang/Real/golden/list.tsv</c>: ids, rules and
/// hashes, no text) and the folder <c>Lang/Real/get.sh</c> puts the texts into
/// (<c>@Data/lang</c> under the test project, or the folder <see cref="FOLDER_VARIABLE"/> names).
/// </summary>
internal static class ProofLangData
{
    #region Constants

    /// <summary>Names the folder of the texts in place of the test project's own.</summary>
    public const string FOLDER_VARIABLE = "WITAI_PROOF_TEXTS";

    private const string DATA_FOLDER = "@Data";
    private const string TEXTS_FOLDER = "lang";
    private const string GOLDEN_ITEMS = "golden/items.jsonl";
    private const string SOURCES = "mathlib";
    private const string SOURCES_COMMIT = "mathlib.commit";
    private const string REAL = "Lang/Real";
    private const string GOLDEN_LIST = "golden/list.tsv";
    private const string MATHLIB_COMMIT = "MATHLIB_COMMIT";
    private const string MATHLIB_LEAN = "MATHLIB_LEAN_GITHASH";
    private const string MANIFEST = "mathlib.manifest.json";
    private const string LIBRARIES = "libraries";
    private const string LIBRARIES_LIST = "libraries.list";
    private const string LEAN = "lean";
    private const char COLUMN = '\t';

    #endregion

    #region Functions

    /// <summary>
    /// The folders of the sources Mathlib is built from and does not hold: Lean's own at the
    /// commit the pins name for Mathlib's Lean, then every package of Mathlib's manifest at the
    /// commit the manifest names. Ignores the calling test when they are not on this machine
    /// (fails it on the build server).
    /// </summary>
    /// <returns>Each source's name and folder, Lean's first.</returns>
    public static List<(string Name, string Folder)> RequireLibraries()
    {
        var list = Require(Path.Combine(Folder(), LIBRARIES_LIST), isFolder: false, "the sources of Mathlib's libraries are");
        var rows = File.ReadAllLines(list).Where(line => line.Length > 0).Select(line => line.Split(' ')).ToList();
        using var manifest = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder(), MANIFEST)));
        var packages = manifest.RootElement.GetProperty("packages").EnumerateArray()
            .ToDictionary(package => package.GetProperty("name").GetString()!, package => package.GetProperty("rev").GetString()!, StringComparer.Ordinal);

        Assert.That(rows[0], Is.EqualTo(new[] { LEAN, rows[0][1], ProofExportData.Pins()[MATHLIB_LEAN] }), "Lean's sources first, at the commit the pins name for Mathlib's Lean");
        Assert.That(rows.Skip(1).ToDictionary(row => row[0], row => row[2], StringComparer.Ordinal), Is.EquivalentTo(packages), "every package of Mathlib's manifest, at its commit");
        return rows.Select(row => (row[0], Path.Combine(Folder(), LIBRARIES, row[0]))).ToList();
    }

    /// <summary>The golden list as committed: one row an item, by the names of the columns.</summary>
    /// <returns>The rows in the list's order.</returns>
    public static List<Dictionary<string, string>> GoldenList()
    {
        var lines = File.ReadAllLines(Committed(GOLDEN_LIST)).Where(line => line.Length > 0).ToList();
        var header = lines[0].Split(COLUMN);
        return lines.Skip(1)
            .Select(line => line.Split(COLUMN))
            .Select(cells => header.Zip(cells).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal))
            .ToList();
    }

    /// <summary>A file committed beside the tests of the real texts.</summary>
    /// <param name="name">Its path under <c>Lang/Real</c>.</param>
    /// <returns>The file's path.</returns>
    public static string Committed(string name)
    {
        return Path.Combine(ProofTestPaths.TestsFolder(), REAL.Replace('/', Path.DirectorySeparatorChar), name.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>
    /// The file of the golden items' texts; ignores the calling test when it is not on this
    /// machine (fails it on the build server, whose job fetches it first).
    /// </summary>
    /// <returns>The path of the file: one JSON object a line.</returns>
    public static string RequireGolden()
    {
        return Require(Path.Combine(Folder(), GOLDEN_ITEMS.Replace('/', Path.DirectorySeparatorChar)), isFolder: false, "the golden items are");
    }

    /// <summary>
    /// The folder of Mathlib's sources at the pinned commit; ignores the calling test when it
    /// is not on this machine (fails it on the build server).
    /// </summary>
    /// <returns>The folder, which holds every <c>.lean</c> file of the repository at its path.</returns>
    public static string RequireSources()
    {
        // The commit is written beside the folder when every file is there: a folder without it is a fetch that did not end.
        var folder = Require(Path.Combine(Folder(), SOURCES), isFolder: true, "Mathlib's sources are");
        var commit = File.ReadAllText(Require(Path.Combine(Folder(), SOURCES_COMMIT), isFolder: false, "Mathlib's sources are")).Trim();
        Assert.That(commit, Is.EqualTo(ProofExportData.Pins()[MATHLIB_COMMIT]), "the sources are of the commit the pins name for Mathlib");
        return folder;
    }

    #endregion

    #region Tools

    private static string Folder()
    {
        return Environment.GetEnvironmentVariable(FOLDER_VARIABLE) is { Length: > 0 } named
            ? named
            : Path.Combine(ProofTestPaths.TestsFolder(), DATA_FOLDER, TEXTS_FOLDER);
    }

    private static string Require(string path, bool isFolder, string what)
    {
        if (isFolder ? Directory.Exists(path) : File.Exists(path))
            return path;

        var message = $"{what} not on this machine ({path}): Lang/Real/get.sh fetches them on the build server";
        if (ProofTestPaths.OnBuildServer)
            Assert.Fail(message);

        Assert.Ignore(message);
        return "";
    }

    #endregion
}
