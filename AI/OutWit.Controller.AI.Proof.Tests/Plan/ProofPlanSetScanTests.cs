using System.Text;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// The pass over a set every step of a run makes: the model's reader with the controller's profile, the taken
/// rows told in the set's order, and their distinct challenge keys counted.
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
    public void TheTakenRowsAreToldInOrderAndTheirKeysCountedTest()
    {
        var path = Write(
            Item("a", "theorem one : True := sorry"), Item("b", "theorem two : True := sorry"), Item("c", "theorem one : True := sorry"),
            Item("d", "theorem one : True := trivial"), "{", Item("e", "theorem one : True := sorry", ",\"open\":[\"Nat\"]"), Item("f", "theorem two : True := sorry"),
            Item("g", "theorem one : True := sorry"));
        var taken = new List<(string Id, int Index)>();

        var scan = ProofPlanSetScan.Read(path, taken: row => taken.Add((row.Id, row.Item!.Index)));

        Assert.Multiple(() =>
        {
            Assert.That(scan.Challenges, Is.EqualTo(3), "refused rows have none, and an item that opens another namespace has another key");
            Assert.That(taken, Is.EqualTo(new[] { ("a", 0), ("b", 1), ("c", 2), ("e", 5), ("f", 6), ("g", 7) }));
            Assert.That((scan.Summary.Rows, scan.Summary.Accepted), Is.EqualTo((8, 6)));
            Assert.That(ProofPlanSetScan.Read(path).Challenges, Is.EqualTo(scan.Challenges), "told of the rows or not, the count is the same");
        });
    }

    [Test]
    public void TheSetIsReadWithTheControllersProfileTest()
    {
        var path = Write(Item("a", "theorem one : True := sorry"));
        var keys = new List<string?>();
        ProofPlanSetScan.Read(path, taken: row => keys.Add(row.Key));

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

        Assert.That(() => ProofPlanSetScan.Read(path, source.Token, _ =>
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
