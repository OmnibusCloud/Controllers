using System.Diagnostics;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// A package on a machine whose import of the profile does not end, with the stand-ins of Lean's programs: the first
/// import that passes its cap is the last the package begins. What it had not begun has no answer from the machine at
/// once, and not after a cap an entry; a process that had imported answers for what is left; every entry has one row;
/// and the next package asks the machine anew.
/// </summary>
[TestFixture]
public sealed class ProofPackageTaskImportTests
{
    #region Constants

    private const string MUTE = "mute";
    private const string OK = "ok";

    /// <summary>How many processes the machine holds at once.</summary>
    private const int PLACES = 4;

    /// <summary>The cap of an import that is to pass it.</summary>
    private static readonly TimeSpan CAP = TimeSpan.FromSeconds(3);

    /// <summary>The cap of an import that is to end, on a build server that is busy.</summary>
    private static readonly TimeSpan LONG = TimeSpan.FromMinutes(1);

    #endregion

    #region Fields

    private ProofProfileFolder m_folder = null!;
    private ProofNodeLeanPrograms m_programs = null!;
    private ProofNodeRig m_rig = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        var setup = ProofPoolFake.RequireSetup(m_folder.Path);
        m_rig = new ProofNodeRig(ProofDegreeFake.Linux(cores: PLACES, total: 64, available: 60), programs: admission => m_programs = new ProofNodeLeanPrograms(admission, setup));
    }

    [TearDown]
    public void TearDown()
    {
        m_rig?.Dispose();
        m_folder?.Dispose();
    }

    #endregion

    #region Item Tests

    [Test]
    public async Task APackageWhoseImportsNeverEndTakesAboutOneCapTest()
    {
        // Through the pool: without the rule each of the twenty-four takes a cap in its turn, four at once.
        (m_programs.Pooled, m_programs.Alone, m_programs.ImportCap) = (MUTE, MUTE, CAP);
        var package = await m_rig.ItemsAsync(Items(24));

        var (result, seconds) = await Timed(() => m_rig.CheckAsync(package));

        Assert.Multiple(() =>
        {
            Assert.That(result.FaultCode, Is.EqualTo(ProofResultWords.PROFILE_UNAVAILABLE), "no item was judged: the package has no answer from this machine");
            Assert.That(seconds, Is.LessThan(4 * CAP.TotalSeconds), "about one cap, and not a cap an item");
            Assert.That(m_programs.Pools.Single().Rows.Select(row => row.Index), Is.EqualTo(Enumerable.Range(0, 24)), "every item has its row");
            Assert.That(m_programs.Pools.Single().Stats.Processes, Is.LessThanOrEqualTo(PLACES), "no import was begun after the first passed its cap");
            Assert.That(m_rig.Log.Text, Does.Contain("the package begins no other"));
        });
    }

    [Test]
    public async Task ASmallPackageBeginsNoImportAfterOnePassedItsCapTest()
    {
        // Each in a process of its own.
        (m_programs.Alone, m_programs.ImportCap) = (MUTE, CAP);
        var package = await m_rig.ItemsAsync(Items(2 * PLACES));

        var result = await m_rig.CheckAsync(package);

        Assert.Multiple(() =>
        {
            Assert.That(result.FaultCode, Is.EqualTo(ProofResultWords.PROFILE_UNAVAILABLE));
            Assert.That(m_programs.Pools, Is.Empty);
            Assert.That(m_programs.Runs, Has.Count.EqualTo(2 * PLACES));
            Assert.That(m_programs.Started, Is.EqualTo(PLACES), "those that ran together, and no other");
        });
    }

    [Test]
    public async Task AProcessThatImportedAnswersForWhatIsLeftTest()
    {
        // One of the four places imports; the items outlast the others' cap.
        const int ITEMS = 40;
        (m_programs.Pooled, m_programs.ImportCap) = (OK + "," + MUTE, TimeSpan.FromSeconds(8));
        var package = await m_rig.ItemsAsync(Items(ITEMS, "sleep 300"));

        var result = await m_rig.CheckAsync(package);
        var rows = m_rig.Rows<ProofCheckRowData>(result, ProofPackageKind.Rows);

        var unavailable = rows.Where(row => row.Row.Execution == ProofResultWords.UNAVAILABLE).ToList();
        var judged = rows.Except(unavailable).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Row.Index), Is.EqualTo(Enumerable.Range(0, ITEMS)), "none lost, none twice");
            Assert.That(unavailable, Has.Count.EqualTo(PLACES - 1), "the items the hung places held, and none they would have taken from the one that works");
            Assert.That(unavailable.Select(row => row.Row.Verdict), Has.All.EqualTo(ProofResultWords.UNDETERMINED));
            Assert.That(judged.Select(row => (row.Row.Verdict, row.Row.Path)), Has.All.EqualTo((ProofResultWords.ACCEPTED, ProofResultWords.POOL)));
            Assert.That(judged.Select(row => row.Export), Has.All.Null, "a run again would begin an import: the verdict stands without an export");
            Assert.That((m_programs.Runs.Count, m_programs.Started), Is.EqualTo((judged.Count, 0)));
            Assert.That(result.Kills, Is.Zero, "a cap ended no item's process: none was started for them");
        });
    }

    #endregion

    #region Package Tests

    [Test]
    public async Task TheNextPackageAsksTheMachineAnewTest()
    {
        (m_programs.Pooled, m_programs.Alone, m_programs.ImportCap) = (MUTE, MUTE, CAP);
        var (first, seconds) = await Timed(async () => await m_rig.CheckAsync(await m_rig.ItemsAsync(Items(24))));

        (m_programs.Pooled, m_programs.Alone, m_programs.ImportCap) = (OK, OK, LONG);
        var rows = m_rig.Rows<ProofCheckRowData>(await m_rig.CheckAsync(await m_rig.ItemsAsync(Items(12))), ProofPackageKind.Rows);

        Assert.Multiple(() =>
        {
            Assert.That(first.FaultCode, Is.EqualTo(ProofResultWords.PROFILE_UNAVAILABLE));
            Assert.That(seconds, Is.LessThan(4 * CAP.TotalSeconds), "the first gave its imports up");
            Assert.That(rows.Select(row => (row.Row.Verdict, row.Row.Path)), Is.EqualTo(Enumerable.Repeat((ProofResultWords.ACCEPTED, ProofResultWords.POOL), 12)));
            Assert.That(m_programs.Started, Is.EqualTo(12), "and the second runs its accepted items again");
        });
    }

    [Test]
    public async Task APackageOfChallengesDoesLikewiseTest()
    {
        (m_programs.Alone, m_programs.ImportCap) = (MUTE, CAP);
        var (first, seconds) = await Timed(async () => await m_rig.ExportAsync(await ChallengesAsync(6 * PLACES)));
        var started = m_programs.Started;

        (m_programs.Alone, m_programs.ImportCap) = (OK, LONG);
        var rows = m_rig.Rows<ProofChallengeRowData>(await m_rig.ExportAsync(await ChallengesAsync(PLACES)), ProofPackageKind.ChallengeRows);

        Assert.Multiple(() =>
        {
            Assert.That(first.FaultCode, Is.EqualTo(ProofResultWords.PROFILE_UNAVAILABLE));
            Assert.That(started, Is.EqualTo(PLACES), "those that ran together, and no other");
            Assert.That(seconds, Is.LessThan(4 * CAP.TotalSeconds), "about one cap, and not a cap a challenge");
            Assert.That(rows.Select(row => row.Verdict), Is.EqualTo(Enumerable.Repeat(ProofResultWords.ACCEPTED, PLACES)), "the next package asks the machine anew");
        });
    }

    #endregion

    #region Tools

    private static async Task<(ProofResultBatchData Result, double Seconds)> Timed(Func<Task<ProofResultBatchData>> work)
    {
        var watch = Stopwatch.StartNew();
        var result = await work();
        TestContext.Out.WriteLine($"{result.FaultCode} {result.FaultMessage} in {watch.Elapsed.TotalSeconds:F1} s");
        return (result, watch.Elapsed.TotalSeconds);
    }

    private static List<ProofItemData> Items(int count, string words = "")
    {
        return [.. Enumerable.Range(0, count).Select(index => new ProofItemData
        {
            Index = index,
            Id = $"item-{index}",
            Challenge = $"theorem t{index} : {index} + 1 = 1 + {index} := by sorry",
            Solution = words.Length == 0 ? "by\n  norm_num" : $"by\n  -- fake:{words}\n  norm_num"
        })];
    }

    private Task<ProofBatchData> ChallengesAsync(int count)
    {
        var entries = Enumerable.Range(0, count).Select(index =>
        {
            var text = $"theorem t{index} : {index} + 1 = 1 + {index} := by sorry";
            return new ProofChallengeEntryData { Index = index, Key = ProofChallengeExport.Key(ProofProfilePins.MANIFEST_SHA256, ProofLangSanitizer.Challenge(text).Value!), Challenge = text };
        }).ToList();
        return m_rig.PackageAsync(ProofPackageKind.Challenges, ProofResultWords.CHALLENGE_EXPORT, entries, entry => entry.Index);
    }

    #endregion
}
