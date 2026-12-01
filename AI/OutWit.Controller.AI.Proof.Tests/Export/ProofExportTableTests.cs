using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// The table of the repeated-entry rule. It holds the entries themselves, so a hash only decides
/// where a key is looked for: with every key sent to one place the verdicts are the same ones,
/// only slower, and the table gives up before slow becomes long.
/// </summary>
[TestFixture]
public sealed class ProofExportTableTests
{
    #region Collision Tests

    [Test]
    public void WhenEveryKeyCollidesAnHonestExportIsStillAcceptedTest()
    {
        // A hash that sends every key to the same slot: every look runs through every key before
        // it. A small export stays within what the looks may cost, and nothing is taken for a repeat.
        var export = ProofExportSample.Tiny();
        export.Bvar(0);
        export.Bvar(1);
        export.App(1, 2);
        export.App(2, 1);
        export.Str(0, "abc");
        export.Str(0, "abd");
        var bytes = export.ToBytes();

        var verdict = ProofExportPrecheck.Check(new MemoryStream(bytes), ProofExportRuns.Expect(bytes), ProofExportLimits.Default, null, CancellationToken.None, _ => 0, out var entries);

        ProofExportRuns.Accepted(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.DuplicatesChecked, Is.True);
            Assert.That(entries.Probes, Is.GreaterThan(entries.Keys * (entries.Keys - 1) / 2), "every key was looked for behind all the keys before it");
        });
    }

    [Test]
    public void WhenEveryKeyCollidesARepeatIsStillFoundTest()
    {
        var export = ProofExportSample.Tiny();
        export.Bvar(0);
        export.App(1, 1);
        export.Str(0, "abc");
        export.App(1, 1, again: true);
        var bytes = export.ToBytes();

        var verdict = ProofExportPrecheck.Check(new MemoryStream(bytes), ProofExportRuns.Expect(bytes), ProofExportLimits.Default, null, CancellationToken.None, _ => 0, out _);

        ProofExportRuns.Refused(verdict, ProofExportCodes.ENTRY_DUPLICATE, export.Lines.Count);
    }

    [Test]
    public void TheVerdictsDoNotDependOnTheHashTest()
    {
        // The base and the base with a repeat, under the table's own hash and under hashes that
        // send every key of a kind to one place, spread the keys by their own bits, or turn the
        // table's hash round: the same two verdicts, member for member.
        var honest = ProofExportSample.Base().Export.ToBytes();
        var repeating = ProofExportSample.Base().Export;
        repeating.Str(0, "Nat", again: true);
        var repeated = repeating.ToBytes();
        Func<ulong, ulong>[] hashes = [key => key >> 58 << 58, key => key, key => key << 35, key => ~ProofExportTable.Mix(key)];

        Assert.Multiple(() =>
        {
            var plain = ProofExportRuns.Check(honest);
            var refusal = ProofExportRuns.Check(repeated);
            Assert.That(plain.DuplicatesChecked, Is.True);
            Assert.That(refusal.Verdict, Is.EqualTo(ProofExportCodes.ENTRY_DUPLICATE));
            foreach (var hash in hashes)
            {
                var accepted = ProofExportPrecheck.Check(new MemoryStream(honest), ProofExportRuns.Expect(honest), ProofExportLimits.Default, null, CancellationToken.None, hash, out _);
                var refused = ProofExportPrecheck.Check(new MemoryStream(repeated), ProofExportRuns.Expect(repeated), ProofExportLimits.Default, null, CancellationToken.None, hash, out _);

                Assert.That(accepted.Is(plain), Is.True, "an honest export: the same verdict under any hash");
                Assert.That(refused.Is(refusal), Is.True, "a repeat: the same refusal under any hash");
            }
        });
    }

    [Test]
    public void AnExportMadeToMakeTheTableSlowIsReadWithoutTheRuleTest()
    {
        // Ten thousand keys in one place would cost fifty million looks. The table gives up when
        // its looks have cost more than sixteen a key, and the export is read on without the rule.
        var export = new ProofExportBuilder();
        for (var index = 0; index < 10_000; index++)
            export.Bvar((ulong)index);
        var bytes = export.ToBytes();

        var verdict = ProofExportPrecheck.Check(new MemoryStream(bytes), ProofExportRuns.Expect(bytes), ProofExportLimits.Default, null, CancellationToken.None, _ => 0, out var entries);

        ProofExportRuns.Accepted(verdict);
        Assert.Multiple(() =>
        {
            Assert.That(verdict.DuplicatesChecked, Is.False);
            Assert.That(entries.Keys, Is.LessThan(1_000));
            Assert.That(entries.Probes, Is.LessThanOrEqualTo(ProofExportTable.PROBES_SLACK + ProofExportTable.PROBES_A_KEY * entries.Keys + 1));
        });
    }

    #endregion

    #region Table Tests

    [Test]
    public void TheTableTakesKeysUntilThreeQuartersOfItAreFullTest()
    {
        var table = new ProofExportTable(1_000);
        var added = 0;
        for (ulong key = 1; key <= 2_000; key++)
        {
            if (!table.TryAdd(key, out _, out var isNew))
                break;

            Assert.That(isNew, Is.True);
            added++;
        }

        Assert.Multiple(() =>
        {
            Assert.That(added, Is.EqualTo(750));
            Assert.That(table.Keys, Is.EqualTo(750));
            Assert.That(table.Slots, Is.EqualTo(1_000));
            Assert.That(table.TryAdd(1, out _, out var again) && !again, Is.True, "a key the table holds is still found when it is full");
        });
    }

    [Test]
    public void AKeyStaysInItsSlotTest()
    {
        var table = new ProofExportTable(4_096);
        var slots = new Dictionary<ulong, uint>();
        for (ulong key = 1; key <= 3_000; key++)
        {
            Assert.That(table.TryAdd(key * 0x9E3779B97F4A7C15UL | 1, out var slot, out _), Is.True);
            slots[key] = slot;
        }

        Assert.Multiple(() =>
        {
            Assert.That(slots.Values, Is.Unique, "a slot holds one key");
            for (ulong key = 1; key <= 3_000; key++)
            {
                Assert.That(table.TryAdd(key * 0x9E3779B97F4A7C15UL | 1, out var slot, out var added), Is.True);
                Assert.That(added, Is.False);
                Assert.That(slot, Is.EqualTo(slots[key]));
            }
        });
    }

    [Test]
    public void TheTablesOwnHashIsAFixedFunctionTest()
    {
        // The finishing steps of SplitMix64, by its published constants: the same on every machine.
        Assert.Multiple(() =>
        {
            Assert.That(ProofExportTable.Mix(0), Is.EqualTo(0UL));
            Assert.That(ProofExportTable.Mix(1), Is.EqualTo(0x5692161D100B05E5UL));
            Assert.That(ProofExportTable.Mix(0x9E3779B97F4A7C15UL), Is.EqualTo(0xE220A8397B1DCDAFUL), "the first output of SplitMix64 from the seed 0");
        });
    }

    [Test]
    public void LooksAtAnHonestTableCostAFewSlotsAKeyTest()
    {
        // Three quarters full, with the table's own hash: far below what the looks may cost.
        var table = new ProofExportTable(400_000);
        for (ulong key = 1; key <= 300_000; key++)
            Assert.That(table.TryAdd(ProofExportKeys.Key(ProofExportKeys.APP, key, key + 1), out _, out _), Is.True);

        TestContext.Out.WriteLine($"{table.Probes} slots read for {table.Keys} keys: {(double)table.Probes / table.Keys:F2} a key");
        Assert.That(table.Probes, Is.LessThan(4 * table.Keys));
    }

    #endregion

    #region Key Tests

    [Test]
    public void AKeyHoldsItsKindAndItsTwoSymbolsTest()
    {
        const ulong most = (1UL << 29) - 1;
        var keys = new HashSet<ulong>();

        Assert.Multiple(() =>
        {
            for (byte kind = 1; kind <= ProofExportKeys.BIG_LOW; kind++)
            {
                foreach (var first in new[] { 0UL, 1UL, most })
                {
                    foreach (var second in new[] { 0UL, 1UL, most })
                        Assert.That(keys.Add(ProofExportKeys.Key(kind, first, second)), Is.True);
                }
            }

            Assert.That(keys, Has.None.EqualTo(0UL), "no key is the empty slot");
        });
    }

    [Test]
    public void TheSymbolOfATextKeepsATextApartFromItsStartsTest()
    {
        var symbols = new HashSet<ulong>();
        byte[][] texts = [[], [0], [0, 0], [0, 0, 0], [1], [1, 0], [1, 0, 0], [0, 1], [0, 0, 1], [0xFF, 0xFF, 0xFF]];

        Assert.Multiple(() =>
        {
            foreach (var text in texts)
            {
                Assert.That(symbols.Add(ProofExportKeys.Chunk(text, last: true)), Is.True);
                if (text.Length == ProofExportKeys.TEXT_BYTES)
                    Assert.That(symbols.Add(ProofExportKeys.Chunk(text, last: false)), Is.True);
            }

            Assert.That(symbols, Is.All.LessThan(1UL << 29));
            Assert.That(ProofExportKeys.Level((1UL << 27) - 1, ProofExportKeys.LEVELS_MORE), Is.LessThan(1UL << 29));
            Assert.That(new[] { ProofExportKeys.Level(5, ProofExportKeys.LEVELS_NONE), ProofExportKeys.Level(5, ProofExportKeys.LEVELS_LAST), ProofExportKeys.Level(5, ProofExportKeys.LEVELS_MORE) }, Is.Unique);
        });
    }

    #endregion
}
