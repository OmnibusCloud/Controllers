using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// What holds of every run, whatever its machines say: runs drawn at random, with machines that are wrong, silent,
/// slow or lost, are planned, taken in and settled whole, and held to what the test itself wrote down of each answer.
/// </summary>
[TestFixture]
public sealed class ProofRunPropertyTests
{
    #region Constants

    private const int RUNS = 40;

    private const int ITEMS = 36;

    private static readonly string[] TRUTHS = ["a", "a", "a", "r", "r", "i", "b", "c", "x", "s"];

    private static readonly string[] OTHERS = ["a", "a-", "a99", "r", "i", "I", "x", "s", "c", "b", "t", "m", "k", "u", "f"];

    private static readonly string[] CHALLENGES = ["e7", "e8", "e-", "c", "t"];

    private static readonly string[] CONFIRMATIONS = ["s", "x", "k", "t", "d", "w", "j"];

    /// <summary>The words that are no answer: the program did not come to its end, or did not run.</summary>
    private static readonly string[] SILENT = ["t", "m", "k", "u", "f"];

    private static readonly ProofFanOut[] AGAIN = [ProofFanOut.REPAIRS, ProofFanOut.RECHECKS, ProofFanOut.DISPUTES];

    /// <summary>
    /// The rounds an item's answers come in. The reviews are not among <see cref="AGAIN"/>: a row two machines settled
    /// goes to them too, where two others refused its export at the pre-check.
    /// </summary>
    private static readonly ProofFanOut[] ROUNDS = [ProofFanOut.ITEMS, .. AGAIN, ProofFanOut.REVIEWS];

    #endregion

    #region Fields

    private readonly Dictionary<(ProofFanOut FanOut, int Index), List<string>> m_said = [];

    /// <summary>What the two machines a challenge was first given to said of it, by its place; an honest one nothing.</summary>
    private readonly Dictionary<int, List<string?>> m_exported = [];

    #endregion

    #region Tests

    [Test]
    public async Task WhatHoldsOfEveryRunHoldsOfRunsDrawnAtRandomTest([Range(1, RUNS)] int seed)
    {
        var random = new Random(seed);
        using var rig = new ProofRunRig(new ProofCheckOptionsData
        {
            AllowNative = random.Next(3) == 0,
            Confirm = random.Next(3) == 0 ? ProofConfirm.Sample : ProofConfirm.All,
            ConfirmRate = 0.3,
            RecheckRate = random.Next(4) == 0 ? 0 : 0.5
        });

        m_said.Clear();
        m_exported.Clear();
        var run = Draw(new ProofRunDrive(rig), random);
        var refused = Enumerable.Range(0, ITEMS).Where(_ => random.Next(12) == 0).ToArray();
        var items = await run.SetAsync(ProofRunDrive.Lines(ITEMS, random.Next(1, 4), refused));
        await run.RunAsync(items);
        var settled = await run.SettleAsync();

        NothingIsInTwoPackages(run);
        NoSettledRowIsSentAgain(run);
        NoSettledChallengeIsSentAgain(run);
        Assert.That(Enumerable.Range(0, ITEMS).Except(refused), Is.EqualTo(run.ItemsOf(ProofFanOut.ITEMS)), "every taken item was sent");
        for (var index = 0; index < ITEMS; index++)
            RowHolds(settled, index, refused.Contains(index));

        var again = await run.SettleAsync(await run.AgainAsync(items, random));
        Assert.That(ProofRunDocuments.ALL.Where(word => again.Text(word) != settled.Text(word)), Is.Empty, "another order of arrival");
    }

    #endregion

    #region Tools

    /// <summary>A pool that is right most of the time.</summary>
    private ProofRunDrive Draw(ProofRunDrive run, Random random)
    {
        var truths = Enumerable.Range(0, ITEMS).Select(index => TRUTHS[random.Next(TRUTHS.Length)] is var truth && truth == "a" ? $"a{index / 2}" : truth).ToArray();
        run.Machines = random.Next(1, 4);
        run.IsBound = random.Next(5) > 0;
        run.Lost = (_, _, _) => random.Next(10) == 0;
        run.Item = (fanOut, index, _) =>
        {
            var word = random.Next(4) > 0 ? truths[index] : OTHERS[random.Next(OTHERS.Length)];
            word = word == "a" ? $"a{random.Next(ITEMS)}" : word;
            if (!m_said.TryGetValue((fanOut, index), out var said))
                m_said[(fanOut, index)] = said = [];

            said.Add(word);
            return word;
        };
        run.Challenge = (fanOut, entry, _) =>
        {
            var word = random.Next(5) > 0 ? null : CHALLENGES[random.Next(CHALLENGES.Length)];
            if (fanOut == ProofFanOut.CHALLENGES)
                (m_exported.TryGetValue(entry.Index, out var said) ? said : m_exported[entry.Index] = []).Add(word);

            return word;
        };
        run.Confirm = (_, _, _) => random.Next(5) > 0 ? null : CONFIRMATIONS[random.Next(CONFIRMATIONS.Length)];
        return run;
    }

    private static void NothingIsInTwoPackages(ProofRunDrive run)
    {
        foreach (var fanOut in ProofFanOut.ALL)
        {
            var entries = fanOut.Entries switch
            {
                ProofPackageKind.Challenges => run.Entries<ProofChallengeEntryData>(fanOut).SelectMany(package => package).Select(entry => entry.Key).ToList(),
                ProofPackageKind.Confirmations => run.Entries<ProofConfirmEntryData>(fanOut).SelectMany(package => package).Select(entry => $"{entry.Key} {entry.Solution.BlobId} {entry.Challenge.BlobId}").ToList(),
                _ => run.ItemsOf(fanOut).Select(index => $"{index}").ToList()
            };
            Assert.That(entries, Is.Unique, fanOut.Word);
        }
    }

    /// <summary>
    /// What two machines said alike in one round is settled; the one exception is a re-check with an acceptance on either
    /// side, the first answer's or its own, that differs from the first answer, which three more machines are asked about.
    /// </summary>
    private void NoSettledRowIsSentAgain(ProofRunDrive run)
    {
        foreach (var fanOut in AGAIN)
        {
            foreach (var index in run.ItemsOf(fanOut))
            {
                var first = Answers(ProofFanOut.ITEMS, index);
                var repair = Answers(ProofFanOut.REPAIRS, index);
                var recheck = Answers(ProofFanOut.RECHECKS, index);
                var standing = first.Count > 0 ? first : repair;
                if (fanOut == ProofFanOut.REPAIRS)
                    Assert.That(first, Is.Empty, $"row {index} had an answer and was repaired");
                else if (fanOut == ProofFanOut.RECHECKS)
                    Assert.That(standing.Distinct().Count() == 1 && !(run.IsBound && IsByTwo(standing)), Is.True, $"row {index} was checked again after {string.Join(' ', standing)}");
                else
                    Assert.That(run.IsBound && (IsByTwo(repair) || (IsByTwo(recheck) && (recheck[0] == standing[0] || (recheck[0][0] != 'a' && standing[0][0] != 'a')))), Is.False,
                        $"row {index} was settled by two and went to three more");
            }
        }
    }

    /// <summary>A challenge goes out once more only where its two copies were not two equal answers, and under the index it had.</summary>
    private void NoSettledChallengeIsSentAgain(ProofRunDrive run)
    {
        var first = run.Entries<ProofChallengeEntryData>(ProofFanOut.CHALLENGES).SelectMany(package => package).ToDictionary(entry => entry.Index);
        foreach (var entry in run.Entries<ProofChallengeEntryData>(ProofFanOut.RECHALLENGES).SelectMany(package => package))
        {
            Assert.That(first[entry.Index].Is(entry), Is.True, $"challenge {entry.Index} went out again as another one");
            Assert.That(m_exported.GetValueOrDefault(entry.Index) is [var one, var other] && one == other && one is not ("t" or "e-"), Is.False, $"challenge {entry.Index} was settled by two and went to three more");
        }
    }

    private void RowHolds(ProofSettledRun run, int index, bool refused)
    {
        var row = run.Rows[index];
        var (status, verdict, assurance) = (row.GetProperty("status").GetString(), row.GetProperty("verdict").GetString(), row.GetProperty("assurance").GetString());
        var confirmation = row.GetProperty("confirmation").GetProperty("result").GetString();
        var rounds = ROUNDS.Select(fanOut => Answers(fanOut, index)).ToList();
        Assert.That(status == ProofRunWords.REFUSED, Is.EqualTo(refused));

        if (verdict == ProofResultWords.ACCEPTED)
        {
            Assert.That(new[] { ProofRunWords.CONFIRMED, ProofRunWords.REFUSED, ProofRunWords.DISPUTED, ProofRunWords.UNAVAILABLE, ProofRunWords.NOT_ASKED }, Does.Contain(confirmation));
            Assert.That(row.GetProperty("export_sha256").GetString() != null || confirmation == ProofRunWords.UNAVAILABLE, Is.True, "without an export nobody was asked");
            Assert.That(assurance == ProofRunWords.COMPLETE, Is.EqualTo(confirmation == ProofRunWords.CONFIRMED && row.GetProperty("confirmation").GetProperty("machines").GetInt32() > 1
                                                                        && run.Report.GetProperty("run").GetProperty("binding").GetString() == ProofRunWords.BOUND));
        }
        else if (status == ProofRunWords.OK && assurance == ProofRunWords.COMPLETE)
            Assert.That(rounds.Any(IsByTwo), Is.True, $"row {index} is complete on {string.Join(" | ", rounds.Select(round => string.Join(' ', round)))}");

        if (status == ProofRunWords.NO_RESULT || (status == ProofRunWords.OK && verdict == ProofResultWords.UNDETERMINED))
            Assert.That(rounds.SelectMany(round => round), Is.Empty, $"row {index} had an answer");
    }

    /// <summary>What the machines answered to an item in a fan-out: the answers, not the silences.</summary>
    private List<string> Answers(ProofFanOut fanOut, int index)
    {
        return m_said.TryGetValue((fanOut, index), out var said) ? [.. said.Where(word => !SILENT.Contains(word))] : [];
    }

    /// <summary>Whether two machines at least gave one answer, more of them than gave any other.</summary>
    private static bool IsByTwo(List<string> answers)
    {
        var counts = answers.GroupBy(word => word).Select(group => group.Count()).OrderDescending().ToList();
        return counts.Count > 0 && counts[0] > 1 && (counts.Count == 1 || counts[1] < counts[0]);
    }

    #endregion
}
