using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Controller.AI.Proof.Tests.Documents;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Run;

/// <summary>
/// What a run costs the server: every activity of it over ten thousand items, all nine fan-outs with something to
/// send, its time and its memory stated in the log and held to bounds, beside the sizes of the ledger and of the
/// documents; and the largest set there can be, in a job of its own. Between the activities a pool without Lean
/// answers as real proofs do: a third rejected with a message, the rest accepted with an export each, eight attempts at
/// a challenge, and machines that are lost, whose programs end, and that disagree here and there.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofRunLoadTests
{
    #region Constants

    /// <summary>The category of the runs that need a machine of their own.</summary>
    public const string LOAD = "Load";

    private const int ITEMS = 10_000;
    private const int ATTEMPTS = 8;
    private const long MEBIBYTE = 1024 * 1024;

    /// <summary>The most an activity may hold at ten thousand items: what it keeps of a run is bytes an item, its working files lie on the disk.</summary>
    private const long MOST_HELD = 64 * MEBIBYTE;

    /// <summary>The most an activity may hold at a million: a few hundred bytes an item where an activity keeps anything of every one.</summary>
    private const long MOST_HELD_LARGEST = 1024 * MEBIBYTE;

    /// <summary>The most an activity may take at ten thousand items, on the slowest machine these tests run on.</summary>
    private static readonly TimeSpan MOST_TIME = TimeSpan.FromSeconds(60);

    /// <summary>The most one may take at a million items and four gigabytes.</summary>
    private static readonly TimeSpan MOST_TIME_LARGEST = TimeSpan.FromMinutes(30);

    /// <summary>The message of a rejected proof.</summary>
    private static readonly string MESSAGE = "unsolved goals\n" + string.Concat(Enumerable.Range(0, 12).Select(at => $"h{at} : a{at} \u2264 b\n")) + "\u22a2 a\u2080 + a\u2081 < 2 * b";

    #endregion

    #region Fields

    private ProofRunRig m_rig = null!;

    private ProofStepMeter m_meter = null!;

    #endregion

    #region Setup

    [SetUp]
    public void Setup()
    {
        m_rig = new ProofRunRig();
        m_meter = new ProofStepMeter();
    }

    [TearDown]
    public void TearDown()
    {
        m_meter.Write();
        m_rig.Dispose();
    }

    #endregion

    #region Load Tests

    [Test]
    public async Task TenThousandItemsCostTheServerLittleTest()
    {
        var (report, ledger) = await SettleAsync(ITEMS, 0);

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("statuses").GetProperty(ProofRunWords.OK).GetInt32(), Is.EqualTo(ITEMS));
            Assert.That(ledger, Is.LessThan(ITEMS * 1_024), "under a kibibyte an item, every fan-out together");
            Assert.That(m_meter.Steps.Where(step => step.Live > MOST_HELD || step.Time > MOST_TIME).Select(step => step.Name), Is.Empty);
        });
    }

    /// <summary>
    /// The same number through the script, the engine and Grid, on five machines whose programs are stand-ins: that the
    /// nine fan-outs carry it, and what it takes beside the proofs. The engine's local host ends a job after 300 seconds.
    /// </summary>
    [Test]
    [Category(LOAD)]
    public async Task TenThousandItemsGoThroughTheScriptTest()
    {
        using var host = new ProofRunHost(5);
        host.TellTheTruth(ATTEMPTS);
        host.Lose([ProofFanOut.ITEMS, ProofFanOut.RECHECKS, ProofFanOut.CHALLENGES, ProofFanOut.CONFIRMATIONS]);

        var watch = Stopwatch.StartNew();
        var run = await host.RunAsync(ProofRunDrive.Lines(ITEMS, ATTEMPTS));
        State(string.Create(CultureInfo.InvariantCulture, $"{ITEMS:N0} items through the script in {watch.Elapsed.TotalSeconds:F0} s, the documents read and held with it"));

        Assert.Multiple(() =>
        {
            Assert.That(ProofRunHost.Untrue(run).Where(row => !row.EndsWith("rejected one_copy/1 none none partial", StringComparison.Ordinal)), Is.Empty, "but for the rejections the sample did not take");
            var packages = run.Integrity.GetProperty("fan_outs").EnumerateArray().Select(fanOut => fanOut.GetProperty("packages").GetInt32()).ToList();
            Assert.That(packages.SkipLast(1), Has.All.GreaterThan(0), "every fan-out had something to send");
            Assert.That(packages[^1], Is.Zero, "but the reviews: an honest pool's confirmations refuse no export at the pre-check");
            Assert.That(run.Alarms, Is.Empty);
        });
    }

    /// <summary>
    /// A million items. Every activity reads what there is of them, and the settlement is given the longest set there
    /// can be: the same items with longer proofs, four gigabytes less what no whole step more fits into.
    /// </summary>
    [Test]
    [Category(LOAD)]
    public async Task TheLargestSetIsSettledTest()
    {
        var items = int.TryParse(Environment.GetEnvironmentVariable("PROOF_LOAD_ITEMS"), NumberStyles.None, CultureInfo.InvariantCulture, out var asked) ? asked : ProofInputLimits.ITEMS;
        var (report, ledger) = await SettleAsync(items, ProofInputLimits.ITEM_SET_BYTES / ProofInputLimits.ITEMS * items);

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("statuses").GetProperty(ProofRunWords.OK).GetInt32(), Is.EqualTo(items));
            Assert.That(report.GetProperty("truncated").GetBoolean(), Is.False);
            Assert.That(ledger, Is.LessThan(items * 1_024L));
            Assert.That(m_meter.Steps.Where(step => step.Live > MOST_HELD_LARGEST || step.Time > MOST_TIME_LARGEST).Select(step => step.Name), Is.Empty);
        });
    }

    #endregion

    #region Tools

    /// <summary>Plays a whole run, measures each of the server's activities, and states the sizes of all it wrote.</summary>
    /// <param name="items">The items.</param>
    /// <param name="bytes">What the set is made as long as before the settlement reads it: the same items with longer proofs; 0: it is left as it is.</param>
    /// <returns>The report's part on the checks, and the bytes of the ledger.</returns>
    private async Task<(JsonElement Report, long Ledger)> SettleAsync(int items, long bytes)
    {
        var drive = new ProofRunDrive(m_rig)
        {
            Step = m_meter.RunAsync,
            Item = Item,
            Lost = (fanOut, place, copy) => copy == 0 && place == 3 && fanOut != ProofFanOut.REPAIRS,
            Challenge = (fanOut, entry, copy) => fanOut == ProofFanOut.CHALLENGES && copy == 1 && entry.Index % 100 == 0 ? "e of another" : null,
            Confirm = (_, entry, copy) => entry.Index % 500 == 1 ? "j" : copy == 0 && entry.Index % 50 == 0 ? "s" : null,
            Message = MESSAGE
        };
        var set = await m_rig.Blobs.UploadBytesAsync([], "items.jsonl");
        await WriteAsync(set, items, 0);
        await drive.RunAsync(set);

        var length = new FileInfo(m_rig.Blobs.PathOf(set)).Length;
        if (length < bytes)
            await WriteAsync(set, items, (int)((bytes - length) / items));

        var settled = Guid.Empty;
        await m_meter.RunAsync("Settle", async () => settled = await ProofSettle.RunAsync(drive.Run, m_rig.Call));

        State($"{"the set",-16} {Size(length)}, and {Size(set)} as the settlement read it");
        State($"{"the ledger's head",-16} {Size(drive.Run)}");
        foreach (var fanOut in ProofFanOut.ALL)
        {
            State(string.Create(CultureInfo.InvariantCulture, $"{fanOut.Word,-16} {drive.Sent[fanOut].Count,7:N0} packages {drive.Sections[fanOut].Entries,9:N0} entries {drive.Returned[fanOut].Count,7:N0} answers, ")
                  + $"records {Size(drive.Sections[fanOut].Bytes)}");
            Assert.That(drive.Sent[fanOut], Is.Not.Empty, $"{fanOut.Word} had something to send");
        }

        var documents = await ProofLedger.OpenAsync(settled, m_rig.Blobs);
        foreach (var word in ProofRunDocuments.ALL)
            State($"{word,-16} {Size(documents.Document(word).BlobId)}");

        var report = ProofDocumentRun.Parse(await File.ReadAllTextAsync(m_rig.Blobs.PathOf(documents.Document(ProofRunDocuments.REPORT).BlobId))).GetProperty("check");
        State(report.GetProperty("verdicts").GetRawText());
        return (report, drive.Sections.Values.Sum(section => section.Bytes));
    }

    private static string? Item(ProofFanOut fanOut, int index, int copy)
    {
        return (index % 1_000) switch
        {
            < 5 => "k",
            < 350 => fanOut == ProofFanOut.RECHECKS && copy == 1 && index % 7 == 0 ? $"a{index}" : "r",
            < 380 => "b",
            _ => null
        };
    }

    /// <summary>Writes the set's file: every item a challenge and a proof, with as many steps more as fit into the bytes a line may be longer.</summary>
    private async Task WriteAsync(Guid set, int items, int more)
    {
        var steps = more / (ProofItemSets.Json(Step(0, 0)).Length - 2);
        await using var writer = new StreamWriter(m_rig.Blobs.PathOf(set), false, new UTF8Encoding(false), 1 << 20);
        for (var index = 0; index < items; index++)
        {
            var challenge = index / ATTEMPTS;
            var solution = "by\n" + string.Concat(Enumerable.Range(0, steps).Select(at => Step(index, at))) + "  linarith [h]";
            await writer.WriteAsync(ProofItemSets.Line($"item-{index}", "", $"theorem t{challenge} (a b : \u211d) (h : a \u2264 b) : a + {challenge} \u2264 b + {challenge} := by sorry", solution) + "\n");
        }
    }

    private static string Step(int index, int at)
    {
        return string.Create(CultureInfo.InvariantCulture, $"  have h{at:D4} : a + {index:D7} * {at:D4} \u2264 b + {index:D7} * {at:D4} := by linarith [h]\n");
    }

    private static void State(string line)
    {
        TestContext.Out.WriteLine(line);
    }

    private string Size(Guid blob)
    {
        return Size(new FileInfo(m_rig.Blobs.PathOf(blob)).Length);
    }

    private static string Size(long bytes)
    {
        return bytes < MEBIBYTE ? string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:N1} KiB") : string.Create(CultureInfo.InvariantCulture, $"{(double)bytes / MEBIBYTE:N2} MiB");
    }

    #endregion
}
