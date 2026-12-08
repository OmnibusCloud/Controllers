using System.Diagnostics;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// A mutation fuzz with a fixed seed: well-formed exports with lines dropped, doubled, swapped
/// and renumbered, keys turned round, metadata nodes added, digits and chains made long,
/// blanks put in, the bytes cut and flipped. Whatever comes out is an acceptance or a refusal with a code of the
/// contract; nothing is thrown, a run allocates no more than its bound, and the same bytes give
/// the same verdict however the stream hands them out.
/// <para>
/// The exports here are not compressed, so the code of a compressed form that cannot be
/// decompressed is the one code this fuzz cannot reach; the fuzz of damaged zstd bytes holds it.
/// </para>
/// </summary>
[TestFixture]
public sealed class ProofExportFuzzTests
{
    #region Constants

    private const int SEED = 20261201;
    private const int ROUNDS = 24_000;
    private const int MOST_CHANGES = 3;

    /// <summary>
    /// What a run may allocate beside its table: the first line buffer, the first blocks of its two lists and of
    /// what it keeps of the names for the axioms used, and what a refusal costs.
    /// </summary>
    private const long RUN_BYTES = (448 + 160) * 1024;

    /// <summary>The codes an export that is not compressed can be refused with.</summary>
    private static readonly string[] PLAIN_CODES = [.. ProofExportCodes.All.Where(code => code != ProofExportCodes.COMPRESSION_INVALID)];

    /// <summary>Limits low enough for a small export to reach every one of them.</summary>
    private static readonly ProofExportLimits LIMITS = new()
    {
        MaxLineBytes = 2_048,
        MaxLiteralDigits = 30,
        MaxTermDepth = 12,
        MaxBytes = 12 * 1024,
        MaxLines = 400,
        MaxDuplicateEntries = 200
    };

    #endregion

    #region Fuzz Tests

    [Test]
    public void AChangedExportIsAcceptedOrRefusedByTheContractTest()
    {
        var random = new Random(SEED);
        var seeds = new (List<string> Lines, string[] Theorems)[]
        {
            (ProofExportSample.Base().Export.Lines, [.. ProofExportSample.THEOREMS]),
            (ProofExportSample.Other().Lines, ["\u03b1.theorem"]),
            (ProofExportSample.Tiny().Lines, [])
        };
        var codes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var accepted = 0;
        var withoutRule = 0;
        long mostAllocated = 0;
        var watch = Stopwatch.StartNew();

        for (var round = 0; round < ROUNDS; round++)
        {
            var (seed, theorems) = seeds[random.Next(seeds.Length)];
            var lines = new List<string>(seed);
            for (var changes = random.Next(MOST_CHANGES + 1); changes > 0; changes--)
                ProofExportMutations.Apply(lines, random.Next(ProofExportMutations.KINDS), random);

            var bytes = System.Text.Encoding.UTF8.GetBytes(string.Concat(lines.Select(line => line + "\n")));
            if (random.Next(4) == 0)
                bytes = ProofExportMutations.Damage(bytes, random);

            var expectations = ProofExportRuns.Expect(bytes, theorems);
            var before = GC.GetAllocatedBytesForCurrentThread();
            var verdict = ProofExportPrecheck.Check(new MemoryStream(bytes, writable: false), expectations, LIMITS);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            var again = ProofExportPrecheck.Check(new ProofPiecesStream(bytes, seed: round), expectations, LIMITS);

            ProofExportRuns.Hold(verdict);
            if (!again.Is(verdict))
                Assert.Fail($"round {round}: the same bytes in other pieces gave another verdict: {verdict} / {again}");

            var bound = RUN_BYTES + ProofExportTable.SlotsFor(bytes.Length, LIMITS.MaxDuplicateEntries) * ProofExportTable.SLOT_BYTES;
            if (allocated > bound)
                Assert.Fail($"round {round}: the run allocated {allocated} bytes for an export of {bytes.Length}, above its bound of {bound} ({verdict})");

            mostAllocated = Math.Max(mostAllocated, allocated);
            if (verdict.IsAccepted)
            {
                accepted++;
                withoutRule += verdict.DuplicatesChecked ? 0 : 1;
            }
            else
            {
                codes[verdict.Verdict] = codes.GetValueOrDefault(verdict.Verdict) + 1;
            }
        }

        watch.Stop();
        TestContext.Out.WriteLine($"{ROUNDS} rounds in {watch.ElapsedMilliseconds} ms: {accepted} accepted ({withoutRule} of them without the repeated-entry rule), {ROUNDS - accepted} refused; the most a run allocated: {mostAllocated} bytes");
        foreach (var (code, count) in codes)
            TestContext.Out.WriteLine($"  {code}: {count}");

        // The fuzz is worth its name only while it reaches both outcomes, and every rule.
        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.GreaterThan(ROUNDS / 10));
            Assert.That(ROUNDS - accepted, Is.GreaterThan(ROUNDS / 2));
            Assert.That(codes.Keys, Is.EquivalentTo(PLAIN_CODES), "every code a plain export can reach is reached");
            Assert.That(PLAIN_CODES, Has.Length.EqualTo(ProofExportCodes.All.Count - 1));
            Assert.That(codes.Values, Is.All.GreaterThan(20), "and none by a fluke");
            Assert.That(withoutRule, Is.GreaterThan(20), "exports past the entries the rule covers are among them");
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)), "the fuzz runs everywhere, every time");
        });
    }

    #endregion
}
