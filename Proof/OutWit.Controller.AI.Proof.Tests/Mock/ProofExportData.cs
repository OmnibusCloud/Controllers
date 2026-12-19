using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The real exports as the tests read them: the committed pins (<c>Export/Real/pins.env</c>:
/// where each export comes from, its digests, what it must declare; no export itself) and the
/// folder <c>Export/Real/get.sh</c> puts the exports into, which is never committed
/// (<c>@Data/exports</c> under the test project, or the folder <see cref="FOLDER_VARIABLE"/> names).
/// </summary>
internal static class ProofExportData
{
    #region Constants

    /// <summary>Names the folder of the exports in place of the test project's own.</summary>
    public const string FOLDER_VARIABLE = "WITAI_PROOF_EXPORTS";

    private const string PINS = "Export/Real/pins.env";
    private const string DATA_FOLDER = "@Data";
    private const string EXPORTS_FOLDER = "exports";
    private const char SEPARATOR = '=';
    private const char COMMENT = '#';
    private const char LIST_SEPARATOR = ',';

    #endregion

    #region Functions

    /// <summary>The pins as committed.</summary>
    /// <returns>Every key with its value.</returns>
    public static IReadOnlyDictionary<string, string> Pins()
    {
        var path = Path.Combine(TestContext.CurrentContext.TestDirectory, PINS.Replace('/', Path.DirectorySeparatorChar));
        return File.ReadAllLines(path)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && line[0] != COMMENT && line.Contains(SEPARATOR))
            .ToDictionary(line => line[..line.IndexOf(SEPARATOR)], line => line[(line.IndexOf(SEPARATOR) + 1)..], StringComparer.Ordinal);
    }

    /// <summary>
    /// The file of an export; ignores the calling test when it is not on this machine (fails it
    /// on the build server, whose job fetches or makes it first).
    /// </summary>
    /// <param name="key">The export's key in the pins (<c>PFR</c>, <c>GRH</c>, ...).</param>
    /// <returns>The path of the compressed export.</returns>
    public static string Require(string key)
    {
        var folder = Environment.GetEnvironmentVariable(FOLDER_VARIABLE) is { Length: > 0 } named
            ? named
            : Path.Combine(ProofTestPaths.TestsFolder(), DATA_FOLDER, EXPORTS_FOLDER);
        var path = Path.Combine(folder, Pins()[key + "_FILE"]);
        if (File.Exists(path))
            return path;

        var message = $"the export is not on this machine ({path}): Export/Real/get.sh fetches or makes it on the build server";
        if (ProofTestPaths.OnBuildServer)
            Assert.Fail(message);

        Assert.Ignore(message);
        return "";
    }

    /// <summary>What an export is held to, by its pins: the Lean build, the theorems, both sizes.</summary>
    /// <param name="key">The export's key in the pins.</param>
    /// <param name="blobBytes">The size of the compressed file.</param>
    /// <returns>The expectations.</returns>
    public static ProofExportExpectations Expect(string key, long blobBytes)
    {
        var pins = Pins();
        return new ProofExportExpectations
        {
            Lean = pins[key + "_LEAN"],
            LeanGithash = pins[key + "_LEAN_GITHASH"],
            Theorems = pins[key + "_THEOREMS"].Split(LIST_SEPARATOR, StringSplitOptions.RemoveEmptyEntries),
            Bytes = long.Parse(pins[key + "_BYTES"]),
            BlobBytes = blobBytes
        };
    }

    #endregion
}
