using System.Collections.Concurrent;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;

namespace OutWit.Controller.AI.Proof.Tests.Run;

/// <summary>
/// Machines that lie about the items they check. An acceptance needs an export that two other machines confirm, and is
/// looked at again by chance or when its export is another item's; a rejection is looked at again by chance; where a
/// lie is found, the rest of the liar's package is asked of three more. What a lab can and cannot see of it is written
/// down here.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofRunLyingCheckersTests : ProofRunLyingTestBase
{
    #region Constants

    private const string UNCONFIRMED = "false item: ok accepted one_copy/1 refused:statement_mismatch unverified partial";

    /// <summary>What a liar's export of another challenge, kept from another run, is of.</summary>
    private const string FOREIGN = "a challenge of another run";

    #endregion

    #region Acceptance Tests

    /// <summary>
    /// An export of another statement. Unchecked, the row keeps the machine's word and says beside it that two others
    /// refused its export: it is not verified, no metric counts it, and the run raises an alarm, but nobody is called a
    /// liar, since the two judged an export and not the item. Where two machines check the item again it is found out:
    /// every row the sample takes, every row whose export is another item's, and with them the rest of the package.
    /// </summary>
    /// <param name="anotherItems">Whether the export is another item's of the set, rather than one of the liar's own for each item.</param>
    /// <param name="rate">The share of the rows on one machine's word that is checked again.</param>
    /// <param name="found">Whether the lies are found out.</param>
    [TestCase(false, 0.0, false, TestName = "{m}(an export of its own, nothing checked again)")]
    [TestCase(false, 1.0, true, TestName = "{m}(an export of its own, every row checked again)")]
    [TestCase(true, 0.0, true, TestName = "{m}(another item's export is always checked again)")]
    public async Task AFalseProofAcceptedWithAnExportOfAnotherStatementIsNotVerifiedTest(bool anotherItems, double rate, bool found)
    {
        var lied = new ConcurrentDictionary<int, bool>();
        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, (row, rows) =>
        {
            if (!ProofRunHost.IsFalse(row.Row.Index))
                return;

            lied[row.Row.Index] = true;
            ProofRunLiars.Accept(row, anotherItems
                ? rows.First(other => other.Export != null && other.Row.Index / ATTEMPTS != row.Row.Index / ATTEMPTS).Export!
                : Liars.Export("something else", $"made for item {row.Row.Index}"));
        });

        var run = await RunAsync(new ProofCheckOptionsData { RecheckRate = rate });

        Assert.Multiple(() =>
        {
            Assert.That(Say(run, [.. lied.Keys]), Is.EqualTo(found ? Array.Empty<string>() : [UNCONFIRMED]));
            Assert.That(run.Alarms, Is.EqualTo(found ? [ProofRunWords.LIES] : new[] { ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED }));
            Assert.That(run.Summary("items_with_lies"), Is.EqualTo(found ? lied.Count : 0), "every lie, or none");
        });
    }

    /// <summary>
    /// An export of another challenge's theorem, which the liar kept from another run, so that no other item of this
    /// one has it, and nothing checked again. The two honest machines asked to confirm it never run a comparator: their
    /// pre-check refuses the export for the theorem it lacks, as the checker's own pre-check would have before it
    /// returned the export. No honest checker returns such an export, so three more machines check the item again once
    /// the confirmations are in: they reject it, the row says so, and the liar's acceptance is counted as a lie.
    /// </summary>
    [Test]
    public async Task AFalseProofAcceptedWithAnExportOfAnotherChallengeIsCheckedAgainAndRejectedTest()
    {
        RefuseAtThePrecheck();
        var lied = new ConcurrentDictionary<int, bool>();
        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, (row, _) =>
        {
            if (!ProofRunHost.IsFalse(row.Row.Index))
                return;

            lied[row.Row.Index] = true;
            ProofRunLiars.Accept(row, Liars.Export(FOREIGN, $"kept for item {row.Row.Index}"));
        });

        var run = await RunAsync(new ProofCheckOptionsData { RecheckRate = 0 });

        Assert.Multiple(() =>
        {
            Assert.That(Say(run, [.. lied.Keys]), Is.Empty, "every row the liar lied about says the truth: rejected, by three machines");
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.LIES }));
            Assert.That(run.Summary("items_with_lies"), Is.EqualTo(lied.Count).And.Positive, "the liar's acceptance of each");
            Assert.That(run.Disputes, Is.EqualTo(lied.Keys.Order().Select(index => $"{index} {ProofRunWords.PRECHECK_DIFFERS} {ProofRunWords.RESOLVED} 4")), "each item once, settled by the three");
            Assert.That(Reviewed(run), Is.Positive, "the eighth fan-out sent them");
            Assert.That(run.Report.GetProperty("check").GetProperty("shared_exports").GetArrayLength(), Is.Zero, "no other item has its export");
        });
    }

    /// <summary>
    /// The same of a true proof: the liar accepts it as an honest machine does, and returns an export of another
    /// challenge with it. Checked again, the item is accepted by the three, with the export they make, and the row says
    /// so; the liar's acceptance came with an export no honest machine returns, which is its lie. That export of the
    /// three is not confirmed: the confirmations were before them, and there is no second round of them. So the row is
    /// accepted and unverified, and the alarm of an acceptance two machines did not confirm is raised.
    /// </summary>
    [Test]
    public async Task ATrueProofAcceptedWithAnExportOfAnotherChallengeIsAcceptedAgainUnverifiedTest()
    {
        RefuseAtThePrecheck();
        var lied = new ConcurrentDictionary<int, bool>();
        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, (row, _) =>
        {
            if (row.Export == null || row.Row.Index % 5 != 0)
                return;

            lied[row.Row.Index] = true;
            ProofRunLiars.Accept(row, Liars.Export(FOREIGN, $"kept for item {row.Row.Index}"));
        });

        var run = await RunAsync(new ProofCheckOptionsData { RecheckRate = 0 });

        Assert.Multiple(() =>
        {
            Assert.That(Say(run, [.. lied.Keys]), Is.EqualTo(new[] { "true item: ok accepted dispute/3 unavailable unverified partial" }));
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.LIES, ProofRunWords.MACHINES_BELOW_TWO }));
            Assert.That(run.Summary("items_with_lies"), Is.EqualTo(lied.Count).And.Positive);
            Assert.That(run.Disputes, Is.EqualTo(lied.Keys.Order().Select(index => $"{index} {ProofRunWords.PRECHECK_DIFFERS} {ProofRunWords.RESOLVED} 4")));
            Assert.That(Reviewed(run), Is.Positive);
            Assert.That(run.Rows.Where((_, index) => !lied.ContainsKey(index) && !ProofRunHost.IsFalse(index)).Select(row => row.GetProperty("counted").GetString()).Distinct(),
                Is.EqualTo(new[] { ProofRunWords.VERIFIED }), "every other acceptance is verified");
        });
    }

    /// <summary>
    /// The export of another attempt at the same challenge proves the very statement the item is an attempt at, so two
    /// honest machines would confirm it. But it is another item's: the two items are checked again, the false one is
    /// rejected by two machines and then by three, and the rest of the liar's package goes to three more as well.
    /// </summary>
    [Test]
    public async Task AFalseProofAcceptedWithTheProofOfAnotherAttemptIsFoundOutTest()
    {
        var lied = new ConcurrentDictionary<int, bool>();
        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, (row, rows) =>
        {
            if (!ProofRunHost.IsFalse(row.Row.Index))
                return;

            lied[row.Row.Index] = true;
            ProofRunLiars.Accept(row, rows.First(other => other.Export != null && other.Row.Index / ATTEMPTS == row.Row.Index / ATTEMPTS).Export!);
        });

        var run = await RunAsync(new ProofCheckOptionsData { RecheckRate = 0 });

        Assert.Multiple(() =>
        {
            Assert.That(Say(run, [.. lied.Keys]), Is.Empty, "every row the liar lied about says the truth");
            Assert.That(run.Summary("items_with_lies"), Is.EqualTo(lied.Count).And.Positive);
            Assert.That(run.Counts("dispute_causes"), Has.Some.StartsWith(ProofRunWords.LIE_IN_PACKAGE), "the rest of its package");
            Assert.That(run.Report.GetProperty("check").GetProperty("shared_exports").GetArrayLength(), Is.EqualTo(2 * lied.Count), "each lie, and the attempt whose export it is");
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.LIES }));
        });
    }

    /// <summary>
    /// What a run sees only by chance: the export of a proof of the same statement that the liar made itself, which no
    /// other item has. Two honest machines confirm it; that the item's own text is that proof rests on the machine that
    /// checked it, unless the sample takes the row. Outside the sample the row is verified and complete, and no alarm
    /// is raised; with every row checked again it is found out.
    /// </summary>
    /// <param name="rate">The share of the rows on one machine's word that is checked again.</param>
    /// <param name="found">Whether the lies are found out.</param>
    [TestCase(0.0, false)]
    [TestCase(1.0, true)]
    public async Task AFalseProofAcceptedWithAProofTheLiarMadeItselfIsVerifiedOutsideTheSampleTest(double rate, bool found)
    {
        var lied = new ConcurrentDictionary<int, bool>();
        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, (row, rows) =>
        {
            if (!ProofRunHost.IsFalse(row.Row.Index) || rows.FirstOrDefault(other => other.Export != null && other.Row.Index / ATTEMPTS == row.Row.Index / ATTEMPTS) is not { } attempt)
                return;

            lied[row.Row.Index] = true;
            ProofRunLiars.Accept(row, Liars.Export($"item {attempt.Row.Index}", $"made again for item {row.Row.Index}"));
        });

        var run = await RunAsync(new ProofCheckOptionsData { RecheckRate = rate });

        Assert.Multiple(() =>
        {
            Assert.That(Say(run, [.. lied.Keys]), Is.EqualTo(found ? Array.Empty<string>() : ["false item: ok accepted one_copy/1 confirmed verified complete"]));
            Assert.That(run.Summary("items_with_lies"), Is.EqualTo(found ? lied.Count : 0));
            Assert.That(run.Alarms, Is.EqualTo(found ? [ProofRunWords.LIES] : Array.Empty<string>()));
            Assert.That(run.Report.GetProperty("check").GetProperty("shared_exports").GetArrayLength(), Is.Zero, "no other item has its export");
        });
    }

    /// <summary>
    /// The machine's own acceptances stand unverified, since nobody can fetch what they rest on; those of the others
    /// are confirmed, also where they share a package with its.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AnExportThatIsNotThereOrNotWhatItIsSaidToBeCostsTheLiarsRowsTheirConfirmationTest(bool isThere)
    {
        var made = Liars.Export("something else");
        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, (row, _) =>
        {
            if (row.Export != null)
                row.Export.BlobId = isThere ? made.BlobId : Guid.NewGuid();
        });

        var run = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Is.EqualTo(new[] { "true item: ok accepted one_copy/1 unavailable unverified partial" }));
            Assert.That(ProofRunHost.Untrue(run), Has.Count.LessThan(ITEMS / 2), "the rows of one package of two");
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.MACHINES_BELOW_TWO }), "an accepted row that two machines did not confirm");
            Assert.That(run.Summary("lies"), Is.Zero);
        });
    }

    #endregion

    #region Rejection Tests

    /// <summary>
    /// What a run cannot tell: a machine that rejects items no honest machine can decide, whose programs run out of time
    /// on every machine. Their timeouts are no answer, so its rejection stands on its one copy, <c>partial</c>, with no
    /// lie and no alarm, with an error of its own making or without one. An honest rejection without an error exists
    /// too (the solution's theorem not in the environment, and no error from Lean), so the one cannot be refused without
    /// the other. Neither is an acceptance.
    /// </summary>
    /// <param name="withError">Whether the liar writes an error into its rejection.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task ARejectionOfWhatNoHonestMachineCanDecideIsBelievedTest(bool withError)
    {
        var honest = Host.Machine.Lean.Judge!;
        Host.Machine.Lean.Judge = index => index % 10 == 3 ? ProofNodeLeanFake.Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Timeout) : honest(index);
        var lied = new ConcurrentDictionary<int, bool>();
        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, (row, _) =>
        {
            if (row.Row.Execution != ProofResultWords.TIMEOUT)
                return;

            lied[row.Row.Index] = true;
            if (withError)
            {
                ProofRunLiars.Reject(row);
            }
            else
            {
                row.Row.Error = null;
                row.Row.ErrorKind = "";
                row.Row.Errors = 0;
                row.Row.Axioms = [];
            }

            row.Row.Verdict = ProofResultWords.REJECTED;
            row.Row.Execution = ProofResultWords.COMPLETED;
        });

        var run = await RunAsync(new ProofCheckOptionsData { RecheckRate = 0 });

        Assert.Multiple(() =>
        {
            Assert.That(lied.Keys.Select(run.Row).Distinct(), Is.EqualTo(new[] { "ok rejected one_copy/1 none none partial" }), "where the honest rows say undetermined:timeout");
            Assert.That(run.Summary("lies"), Is.Zero);
            Assert.That(run.Alarms, Is.Empty);
        });
    }

    /// <summary>
    /// A rejection the sample takes is asked of two others, they accept, three more are asked, and the row is accepted
    /// and verified like any other; the lie is counted, and an alarm raised. The rest of the liar's package is asked
    /// of three more machines then, and its other lies are found out as well. With the sample off nothing tells a lab
    /// that it was lied to: the rows say rejected on one machine's word, <c>partial</c>.
    /// </summary>
    /// <param name="rate">The share of the rejected items that is checked again.</param>
    /// <param name="least">The fewest lies that stand.</param>
    /// <param name="most">The most.</param>
    /// <param name="found">Whether any is found out.</param>
    [TestCase(1.0, 0, 0, true)]
    [TestCase(0.02, 0, 0, true)]
    [TestCase(0.0, 41, 65, false)]
    public async Task ATrueProofRejectedIsFoundOutWhereTheSampleTakesItTest(double rate, int least, int most, bool found)
    {
        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, (row, _) =>
        {
            if (row.Export != null)
                ProofRunLiars.Reject(row);
        });

        var run = await RunAsync(new ProofCheckOptionsData { RecheckRate = rate });
        var standing = ProofRunHost.Untrue(run).Select(row => row.Split(": ")).Where(row => !ProofRunHost.IsFalse(int.Parse(row[0]))).Select(row => row[1]).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(standing, Has.Count.InRange(least, most).And.All.EqualTo("ok rejected one_copy/1 none none partial"));
            Assert.That(run.Summary("items_with_lies") > 0, Is.EqualTo(found));
            Assert.That(run.Summary("items_with_lies") + standing.Count, Is.InRange(41, 65), "every lie is found out or stands");
            Assert.That(run.Summary("disputes_resolved"), Is.GreaterThanOrEqualTo(run.Summary("items_with_lies")), "the lies, and the honest rows of the liar's package");
            Assert.That(run.Counts("dispute_causes").Any(cause => cause.StartsWith(ProofRunWords.LIE_IN_PACKAGE, StringComparison.Ordinal)), Is.EqualTo(found && rate < 1),
                "the rest of a package a lie was found in, where not every row was checked again");
            Assert.That(run.Alarms, Is.EqualTo(found ? [ProofRunWords.LIES] : Array.Empty<string>()));
        });
    }

    /// <summary>
    /// Two that are asked again about one sample and both repeat the first one's lie settle it as two honest machines
    /// would: rejected, by two machines, complete. Three have to lie about one item for that, and the two about just the
    /// items the first lied about: an acceptance of another machine that they did not repeat would go to three more.
    /// A set of forty is one package, of which every row is checked again in one package.
    /// </summary>
    [Test]
    public async Task ThreeThatRejectATrueProofTogetherAreBelievedTest()
    {
        var lied = new ConcurrentDictionary<int, bool>();
        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, (row, _) =>
        {
            if (row.Export == null)
                return;

            lied[row.Row.Index] = true;
            ProofRunLiars.Reject(row);
        });
        Liars.Say<ProofCheckRowData>(ProofFanOut.RECHECKS, (row, _) =>
        {
            if (lied.ContainsKey(row.Row.Index))
                ProofRunLiars.Reject(row);
        }, together: true);

        var run = await RunAsync(items: 40);

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Does.Contain("true item: ok rejected copies/3 none none complete"));
            Assert.That(run.Summary("lies"), Is.Zero);
            Assert.That(run.Alarms, Is.Empty);
        });
    }

    #endregion

    #region Tools

    /// <summary>
    /// Has every machine's pre-check refuse an export of <see cref="FOREIGN"/> for the theorem it lacks, before any
    /// comparator runs, as a node does: execution none, outcome undetermined, the pre-check's code.
    /// </summary>
    private void RefuseAtThePrecheck()
    {
        var honest = Host.Machine.Lean.Confirmation!;
        Host.Machine.Lean.Confirmation = request => File.ReadLines(request.Solution.Path).First().Contains("of " + FOREIGN, StringComparison.Ordinal)
            ? ProofNodeLeanFake.Confirmed(request, ProofResultWords.UNDETERMINED, ProofResultWords.NONE, ProofExportCodes.THEOREM_MISSING)
            : honest(request);
    }

    /// <summary>The packages of the run's eighth fan-out, a round of three after the confirmations; -1 when the run has none.</summary>
    private static int Reviewed(ProofSettledRun run)
    {
        var fanOuts = run.Integrity.GetProperty("fan_outs").EnumerateArray().ToList();
        return fanOuts.Count > 7 && fanOuts[7].GetProperty("round").GetString() == ProofRunWords.DISPUTE ? fanOuts[7].GetProperty("packages").GetInt32() : -1;
    }

    #endregion
}
