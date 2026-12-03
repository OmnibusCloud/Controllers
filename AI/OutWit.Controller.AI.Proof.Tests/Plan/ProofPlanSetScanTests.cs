using System.Text;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// The pass over a set every step of a run makes: the model's reader with the controller's profile, and the
/// taken items of each challenge key in the order the set first names the keys.
/// </summary>
[TestFixture]
public sealed class ProofPlanSetScanTests
{
    #region Fields

    private string m_folder = null!;

    #endregion

    #region Setup

    [SetUp]
    public void Setup()
    {
        m_folder = Path.Combine(Path.GetTempPath(), $"proof-scan-{Guid.NewGuid():N}");
        Directory.CreateDirectory(m_folder);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(m_folder, recursive: true);
    }

    #endregion

    #region Tests

    [Test]
    public void TheKeysAreCountedInTheOrderTheSetNamesThemTest()
    {
        var path = Write(
            Item("a", "theorem one : True := sorry"), Item("b", "theorem two : True := sorry"), Item("c", "theorem one : True := sorry"),
            Item("d", "theorem one : True := trivial"), "{", Item("e", "theorem one : True := sorry", ",\"open\":[\"Nat\"]"), Item("f", "theorem two : True := sorry"),
            Item("g", "theorem one : True := sorry"));
        var taken = new List<(string Id, int Group)>();

        var scan = ProofPlanSetScan.Read(path, taken: (row, group) => taken.Add((row.Id, group)));

        Assert.Multiple(() =>
        {
            Assert.That(scan.Groups, Is.EqualTo(new[] { 3, 2, 1 }), "refused rows are in none, and an item that opens another namespace has another key");
            Assert.That(taken, Is.EqualTo(new[] { ("a", 0), ("b", 1), ("c", 0), ("e", 2), ("f", 1), ("g", 0) }));
            Assert.That((scan.Summary.Rows, scan.Summary.Accepted), Is.EqualTo((8, 6)));
            Assert.That(ProofPlanSetScan.Read(path).Groups, Is.EqualTo(scan.Groups), "told of the rows or not, the count is the same");
        });
    }

    [Test]
    public void TheSetIsReadWithTheControllersProfileTest()
    {
        var path = Write(Item("a", "theorem one : True := sorry"));
        var keys = new List<string?>();
        ProofPlanSetScan.Read(path, taken: (row, _) => keys.Add(row.Key));

        using var stream = File.OpenRead(path);
        using var reader = new ProofItemSetReader(stream, ProofProfilePins.MANIFEST_SHA256);
        Assert.That(reader.TryRead(out var expected), Is.True);
        Assert.That(keys, Is.EqualTo(new[] { expected!.Key }));
    }

    [Test]
    public void ACancelledJobStopsAtTheNextRowTest()
    {
        var path = Write([.. Enumerable.Range(0, 50).Select(at => Item($"i{at}", "theorem one : True := sorry"))]);
        using var source = new CancellationTokenSource();
        var rows = 0;

        Assert.That(() => ProofPlanSetScan.Read(path, source.Token, (_, _) =>
        {
            if (++rows == 10)
                source.Cancel();
        }), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(rows, Is.EqualTo(10));
    }

    #endregion

    #region Tools

    private static string Item(string id, string challenge, string more = "")
    {
        return ProofItemSets.Line(id, more, challenge, "by trivial");
    }

    private string Write(params string[] lines)
    {
        var path = Path.Combine(m_folder, "items.jsonl");
        File.WriteAllText(path, string.Join('\n', lines), new UTF8Encoding(false));
        return path;
    }

    #endregion
}
