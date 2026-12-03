using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The profile the controller's own code prepared, used as a node uses it: Lean of the pinned version,
/// the controller's module, the pool's program, on every platform with one small import of Mathlib;
/// and where the build runner holds the whole profile in memory, golden items on both paths, with
/// the verdicts of the committed list. Nothing of it is fetched or built by the tests, and using it
/// writes nothing into it.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[NonParallelizable]
public sealed class ProofProfileRealTests
{
    #region Constants

    /// <summary>How many golden items run: the first of the mixed order, which is the same on every platform and holds most of the list's verdicts.</summary>
    private const int ITEMS = 20;

    private const string CHALLENGE = "theorem small (p q : Prop) (h : p \u2227 q) : q \u2227 p := by sorry";
    private const string SOLUTION = "by exact and_comm.mp h";

    #endregion

    #region Fields

    private ProofProfileAnswer m_answer = null!;
    private ProofLeanSetup m_setup = null!;
    private string m_work = "";

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        m_answer = ProofProfileReal.Require();
        m_setup = m_answer.Setup!;
        m_work = Path.Combine(ProofLeanData.Work(), "profile");
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        m_answer?.Dispose();
    }

    #endregion

    #region Small Tests

    [Test]
    [Category(ProofProfileReal.SMALL)]
    public void LeanAndWhatIsBuiltWithItAreThePinnedOnesTest()
    {
        var lines = new ProofLeanPreludeLines();
        var folder = Path.Combine(m_work, "version");
        Directory.CreateDirectory(folder);
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = m_setup.Lean, Arguments = ["--version"], Folder = folder, Environment = ProofLeanEnvironment.For(m_setup, folder, ""), WallCap = TimeSpan.FromMinutes(2)
        }, lines);
        var module = File.ReadAllBytes(Path.Combine(m_setup.SearchPath[^1], ProofLangPrelude.MODULE + ".olean"));

        TestContext.Out.WriteLine(lines.Text.Trim());
        TestContext.Out.WriteLine($"the controller's module: {module.Length} bytes, SHA-256 {Convert.ToHexStringLower(SHA256.HashData(module))}");
        TestContext.Out.WriteLine($"the pool's program: {new FileInfo(m_setup.Repl).Length} bytes, SHA-256 {Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(m_setup.Repl)))}");
        TestContext.Out.WriteLine($"folders of compiled modules: {m_setup.SearchPath.Count}");

        Assert.Multiple(() =>
        {
            Assert.That(process.ExitCode, Is.Zero);
            Assert.That(lines.Text, Does.Contain("version " + ProofProfilePins.LEAN_VERSION).And.Contain(ProofProfilePins.LEAN_GITHASH));
            Assert.That(Convert.ToHexStringLower(SHA256.HashData(module)), Is.EqualTo(ProofProfilePins.MODULE_SHA256));
        });
    }

    [Test]
    [Category(ProofProfileReal.SMALL)]
    public void AnItemThatImportsASmallModuleIsCheckedOnBothPathsTest()
    {
        // The profile's files are read and Lean's are: the machine need not hold the profile for it.
        var admission = new ProofDegreeAdmission(() => new ProofDegreeMachine { Platform = ProofDegreePlatform.Linux, Cores = 4, TotalMemory = 64L << 30, AvailableMemory = 64L << 30 });
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE).Value!;
        var header = new ProofLangHeader { Imports = ["Mathlib.Logic.Relator"], MaxHeartbeats = 200_000 };
        var item = new ProofLeanItem
        {
            Folder = Path.Combine(m_work, "small"),
            Assembly = ProofLangAssembler.Assemble(header, ProofLangSanitizer.Solution(challenge, SOLUTION).Value!, []),
            ImportLines = header.Imports.Count + 1,
            HardCap = TimeSpan.FromMinutes(10)
        };

        var fresh = ProofLeanRun.Check(m_setup, item, admission: admission);
        var pool = ProofPool.Run(m_setup, [item], new ProofPoolOptions { Degree = 1, Folder = Path.Combine(m_work, "small-pool"), Admission = admission }).Rows[0];

        TestContext.Out.WriteLine($"fresh: {ProofLeanGolden.Word(fresh)} in {fresh.Seconds:F1} s, {fresh.PeakMemory >> 20} MiB; pool: {ProofLeanGolden.Word(pool.Result)} on the {pool.Path} path in {pool.Result.Seconds:F1} s");
        Assert.Multiple(() =>
        {
            Assert.That(ProofLeanGolden.Word(fresh), Is.EqualTo(ProofCheckWords.ACCEPTED), fresh.FirstError);
            Assert.That(ProofLeanGolden.Word(pool.Result), Is.EqualTo(ProofCheckWords.ACCEPTED), pool.Result.FirstError);
            Assert.That(pool.Path, Is.EqualTo(ProofPoolPath.Pool), "the loop itself answered, not the fresh path behind it");
        });
        NothingWasAdded();
    }

    #endregion

    #region Golden Tests

    [Test]
    [Category(ProofProfileReal.ITEMS)]
    public void GoldenItemsHaveTheVerdictsOfTheListOnTheFreshPathTest()
    {
        var items = Items();
        var results = items.Select(item => ProofLeanRun.Check(m_setup, item.Item!, module: true)).ToList();

        Judge(items, results, "fresh");

        // The exporter reads the same files: every accepted item is exported from its module.
        var exports = items.Zip(results).Where(pair => pair.Second.Verdict == ProofCheckVerdict.Accepted)
            .Select(pair => (pair.First.Id, Export: ProofCheckExports.Written(m_setup, pair.First.Item!, pair.Second))).ToList();
        TestContext.Out.WriteLine($"exported: {exports.Count(export => export.Export.IsExported)} of {exports.Count} accepted");
        Assert.That(exports, Is.Not.Empty);
        Assert.That(exports.Where(export => !export.Export.IsExported).Select(export => $"{export.Id}: {export.Export.Outcome}: {export.Export.Reason}"), Is.Empty);
        NothingWasAdded();
    }

    [Test]
    [Category(ProofProfileReal.ITEMS)]
    public void GoldenItemsHaveTheVerdictsOfTheListOnThePoolTest()
    {
        var items = Items();
        var run = ProofPool.Run(m_setup, items.Select(item => item.Item!).ToList(), new ProofPoolOptions { Degree = 1, Folder = Path.Combine(m_work, "pool") });

        TestContext.Out.WriteLine(run.Stats.Describe());
        Judge(items, run.Rows.Select(row => row.Result).ToList(), "pool");
        Assert.That(run.Stats.Pooled, Is.GreaterThan(ITEMS / 2), "the pool answered, not the fresh path behind it");
        NothingWasAdded();
    }

    #endregion

    #region Tools

    private List<ProofLeanGoldenItem> Items()
    {
        var items = ProofLeanGolden.Items(Path.Combine(m_work, "items")).Where(item => item.Item != null).Take(ITEMS).ToList();
        Assert.That(items, Has.Count.EqualTo(ITEMS));
        return items;
    }

    private static void Judge(List<ProofLeanGoldenItem> items, List<ProofCheckResult> results, string path)
    {
        var rows = items.Zip(results).Select(pair => (pair.First.Id, pair.First.Expected, Got: ProofLeanGolden.Word(pair.Second), pair.Second.Seconds)).ToList();
        TestContext.Out.WriteLine($"{path}: {rows.Count} items, {rows.Sum(row => row.Seconds):F0} s: {ProofLeanGolden.Counts(rows.Select(row => row.Got))}");
        Assert.That(rows.Where(row => row.Got != row.Expected).Select(row => $"{row.Id}: {row.Got}, the list {row.Expected}"), Is.Empty);
    }

    /// <summary>Lean and the pool read the profile and write nothing into it: every folder has the files it was given, and no other.</summary>
    private void NothingWasAdded()
    {
        foreach (var files in new[] { m_setup.Root, m_setup.Profile, m_setup.SearchPath[^1], Path.GetDirectoryName(m_setup.Repl)! })
        {
            var list = ProofProfileList.Read(File.ReadAllBytes(Path.Combine(files, "..", ProofProfileHeld.LIST)))!;
            Assert.That(ProofProfileWalk.Files(files).Count(), Is.EqualTo(list.Entries.Count));
            Assert.That(list.Lacks(files), Is.Null);
        }
    }

    #endregion
}
