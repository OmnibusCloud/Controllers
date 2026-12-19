using System.Diagnostics;
using System.Globalization;
using System.Text;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.ItemSet;

/// <summary>
/// The largest set by rows: a million short items, made as they are read, and one more. The time and the
/// memory the reader holds are stated in the log and held to bounds; so are a million lines that are no
/// items at all, the dearest ones to refuse.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofItemSetSizeTests
{
    #region Constants

    private const int MEBIBYTE = 1024 * 1024;

    /// <summary>The most a million rows may take on the slowest machine these tests run on. A fast one needs a tenth of it.</summary>
    private static readonly TimeSpan MOST_TIME = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The most memory the reader may hold at any time: the ids of a million rows (their 128 bits and their
    /// line in a table that has just been made twice as large), and little else.
    /// </summary>
    private const long MOST_HELD = 160L * MEBIBYTE;

    /// <summary>How often the held memory is looked at: so many rows apart.</summary>
    private const int LOOK_ROWS = 100_000;

    private const int PIECE_LINES = 500;
    private const int CHALLENGES = 1_000;

    #endregion

    #region Size Tests

    [Test]
    public void AMillionShortItemsAreReadInBoundedTimeAndMemoryTest()
    {
        var (summary, held) = Measure("short items", at => string.Create(CultureInfo.InvariantCulture,
            $"{{\"id\":\"item-{at:D7}\",\"challenge\":\"theorem t{at % CHALLENGES} (n : Nat) : n + {at % CHALLENGES} = {at % CHALLENGES} + n := by sorry\",\"solution\":\"by\\n  omega\"}}\n"));

        Assert.Multiple(() =>
        {
            Assert.That((summary.Accepted, summary.Refused, summary.Truncated), Is.EqualTo((ProofInputLimits.ITEMS, 1, true)), "a million items, and the one behind them");
            Assert.That(summary.RefusalCodes.Keys, Is.EqualTo(new[] { ProofRunRefusals.TOO_MANY_ITEMS }));
            Assert.That(held, Is.LessThan(MOST_HELD));
        });
    }

    [Test]
    public void AMillionLinesThatAreNoItemsAreRefusedInBoundedTimeAndMemoryTest()
    {
        var (summary, held) = Measure("lines that are no items", _ => "{\"id\":\n");

        Assert.Multiple(() =>
        {
            Assert.That((summary.Accepted, summary.Refused, summary.Truncated), Is.EqualTo((0, ProofInputLimits.ITEMS + 1, true)));
            Assert.That(summary.Refusals, Has.Count.EqualTo(ProofCheckPreflightData.MAX_REFUSALS), "the first of them are kept, and no more");
            Assert.That(held, Is.LessThan(MOST_HELD / 8));
        });
    }

    #endregion

    #region Tools

    private static (ProofItemSetSummary Summary, long Held) Measure(string what, Func<int, string> line)
    {
        using var stream = new ProofPiecesStream(Pieces(line));
        var before = GC.GetTotalMemory(forceFullCollection: true);
        var most = 0L;
        var looking = TimeSpan.Zero;
        var watch = Stopwatch.StartNew();

        using var reader = new ProofItemSetReader(stream, ProofItemSets.PROFILE);
        while (reader.TryRead(out _))
        {
            if (reader.Summary.Rows % LOOK_ROWS != 0)
                continue;

            var look = Stopwatch.StartNew();
            most = Math.Max(most, GC.GetTotalMemory(forceFullCollection: true) - before);
            looking += look.Elapsed;
        }

        var took = watch.Elapsed - looking;
        TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{reader.Summary.Rows:N0} {what}, {reader.Summary.BytesRead / MEBIBYTE:N0} MiB, in {took.TotalSeconds:F1} s ({took.TotalMicroseconds / reader.Summary.Rows:F1} us a row, the making of the lines with it); held at most {most / MEBIBYTE:N0} MiB"));

        Assert.That(took, Is.LessThan(MOST_TIME));
        return (reader.Summary, most);
    }

    private static IEnumerable<ReadOnlyMemory<byte>> Pieces(Func<int, string> line)
    {
        // A few items more than a set may have: the one behind the last is refused, and the rest not read.
        for (var at = 0; at < ProofInputLimits.ITEMS + PIECE_LINES; at += PIECE_LINES)
        {
            var piece = new StringBuilder();
            for (var of = 0; of < PIECE_LINES; of++)
                piece.Append(line(at + of));

            yield return Encoding.UTF8.GetBytes(piece.ToString());
        }
    }

    #endregion
}
