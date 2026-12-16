using System.Globalization;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The export without Lean: a folder of its own with an empty toolchain, an item's folder that
/// holds a compiled module (an empty file: the stand-in does not read it) and what the stand-in of
/// the exporter writes (<c>Lean/fake_export.py</c>, run by the machine's Python in the exporter's
/// place), which it is told by a file of orders; what the stand-in was given is read back. A run of
/// the item itself is the stand-in of <c>lean</c>'s (<see cref="ProofPoolFake"/>).
/// </summary>
internal sealed class ProofExportFake : IDisposable
{
    #region Constants

    private const string SCRIPT = "fake_export.py";
    private const string ITEM_SCRIPT = "fake_item.py";
    private const string ORDERS = "fake_export.json";
    private const string ARGUMENTS = "fake_export_args.json";
    private const string ENVIRONMENT = "fake_export_env.json";
    private const string PAYLOAD = "payload.ndjson";
    private const string RUNS = "fake_export_runs.txt";

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the folders and the setup. Ignores the calling test when the machine has no Python
    /// (fails it on the build server).
    /// </summary>
    public ProofExportFake()
    {
        var python = ProofPoolFake.Python();
        if (python == null)
        {
            const string MESSAGE = "No Python is on this machine's path: the tests of the export run the stand-in of the exporter with it.";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(MESSAGE);

            Assert.Ignore(MESSAGE);
        }

        Folder = Path.Combine(Path.GetTempPath(), "proof-export-" + Guid.NewGuid().ToString("N"));
        var root = Path.Combine(Folder, "toolchain");
        Directory.CreateDirectory(Path.Combine(root, "bin"));
        ItemFolder = Path.Combine(Folder, "item");
        Directory.CreateDirectory(ItemFolder);
        File.WriteAllBytes(Path.Combine(ItemFolder, ProofLeanRun.COMPILED), []);
        Setup = new ProofLeanSetup
        {
            Root = root,
            SearchPath = [Path.Combine(Folder, "library")],
            Elaborator = python!,
            ElaboratorArguments = ["-I", Path.Combine(TestContext.CurrentContext.TestDirectory, "Lean", ITEM_SCRIPT)],
            Exporter = python!,
            ExporterArguments = ["-I", Path.Combine(TestContext.CurrentContext.TestDirectory, "Lean", SCRIPT)]
        };
    }

    #endregion

    #region Functions

    /// <summary>An item of a challenge of the given theorem, in the item's folder.</summary>
    /// <param name="theorem">The theorem's name.</param>
    /// <param name="words">The words of the stand-in of <c>lean</c>; empty: it accepts the item.</param>
    /// <param name="hardCap">The item's hard cap; null: the default.</param>
    /// <returns>The item.</returns>
    public ProofLeanItem Item(string theorem, string words = "", TimeSpan? hardCap = null)
    {
        var challenge = ProofLangSanitizer.Challenge($"theorem {theorem} : 1 + 1 = 2 := by sorry").Value!;
        var solution = ProofLangSanitizer.Solution(challenge, words.Length == 0 ? "by\n  norm_num" : $"by\n  -- fake:{words}\n  norm_num").Value!;
        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = 200_000 };
        return new ProofLeanItem { Folder = ItemFolder, Assembly = ProofLangAssembler.Assemble(header, solution), ImportLines = 2, HardCap = hardCap ?? ProofLeanItem.DEFAULT_HARD_CAP };
    }

    /// <summary>Writes the bytes the stand-in writes, a well-formed export of the theorems <c>sum_true</c>, <c>sum_other</c>, <c>sum_slow</c> unless others are given.</summary>
    /// <param name="bytes">The bytes; null: the sample export.</param>
    /// <returns>The file's name, in the item's folder.</returns>
    public string Payload(byte[]? bytes = null)
    {
        File.WriteAllBytes(Path.Combine(ItemFolder, PAYLOAD), bytes ?? ProofExportSample.Base().Export.ToBytes());
        return PAYLOAD;
    }

    /// <summary>Tells the stand-in what to do.</summary>
    /// <param name="payload">The file whose bytes it writes; empty: none.</param>
    /// <param name="exit">The code it ends with.</param>
    /// <param name="stderr">What it writes on its standard error.</param>
    public void Orders(string payload, int exit, string stderr = "")
    {
        File.WriteAllText(Path.Combine(ItemFolder, ORDERS), JsonSerializer.Serialize(Order(payload, exit, stderr)));
    }

    /// <summary>Tells the stand-in what to do on its first run, writing nothing, and on every run after it.</summary>
    /// <param name="firstExit">The code its first run ends with.</param>
    /// <param name="firstStderr">What its first run writes on its standard error.</param>
    /// <param name="payload">The file whose bytes the runs after the first write; empty: none.</param>
    /// <param name="exit">The code the runs after the first end with.</param>
    public void OrdersAfterAFirstRun(int firstExit, string firstStderr, string payload, int exit)
    {
        var orders = Order(payload, exit, "");
        orders["first"] = Order("", firstExit, firstStderr);
        File.WriteAllText(Path.Combine(ItemFolder, ORDERS), JsonSerializer.Serialize(orders));
    }

    /// <summary>The arguments the stand-in was given behind its own script.</summary>
    /// <returns>The arguments.</returns>
    public IReadOnlyList<string> Arguments()
    {
        return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(Path.Combine(ItemFolder, ARGUMENTS)))!;
    }

    /// <summary>The environment the stand-in ran with.</summary>
    /// <returns>The variables.</returns>
    public IReadOnlyDictionary<string, string> Environment()
    {
        return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(ItemFolder, ENVIRONMENT)))!;
    }

    /// <summary>Removes the folders. Never throws.</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    #endregion

    #region Tools

    private static Dictionary<string, object> Order(string payload, int exit, string stderr)
    {
        return new Dictionary<string, object> { ["payload"] = payload, ["exit"] = exit, ["stderr"] = stderr };
    }

    #endregion

    #region Properties

    /// <summary>The fake's own folder.</summary>
    public string Folder { get; }

    /// <summary>The item's folder: the compiled module, the orders, the payload, and what the stand-in left.</summary>
    public string ItemFolder { get; }

    /// <summary>The setup whose exporter is the stand-in.</summary>
    public ProofLeanSetup Setup { get; }

    /// <summary>Whether the stand-in ran.</summary>
    public bool Ran => File.Exists(Path.Combine(ItemFolder, ARGUMENTS));

    /// <summary>How many times the stand-in ran in the item's folder.</summary>
    public int Runs => File.Exists(Path.Combine(ItemFolder, RUNS)) ? int.Parse(File.ReadAllText(Path.Combine(ItemFolder, RUNS)).Trim(), CultureInfo.InvariantCulture) : 0;

    #endregion
}
