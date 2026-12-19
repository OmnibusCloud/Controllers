using System.Collections.Concurrent;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;

namespace OutWit.Controller.AI.Proof.Tests.Run;

/// <summary>
/// Machines that lie about a challenge's export or in a confirmation. One of them changes nothing a lab reads of an
/// item; two that were given the same challenge, or the same confirmation, and lie together are believed, and that is
/// written down here.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofRunLyingConfirmersTests : ProofRunLyingTestBase
{
    #region Constants

    private const string REFUSED = "false item: ok accepted one_copy/1 refused:statement_mismatch unverified partial";

    #endregion

    #region Challenge Tests

    /// <summary>
    /// The other machine's export differs from the liar's, and three more are asked: the two honest ones of them give the
    /// same export, and the items are held to theirs, so every row is as in an honest run, also where the liar tells its
    /// lie again among the three. Every lie it told is counted, and two alarms say that a machine's export of a challenge
    /// is another than the rest's.
    /// </summary>
    /// <param name="anotherChallenges">Whether the export is another challenge's of the package, rather than one of the liar's own.</param>
    /// <param name="twice">Whether the liar lies in the second round too.</param>
    [TestCase(false, true)]
    [TestCase(true, true)]
    [TestCase(false, false)]
    public async Task AChallengesExportOfAnotherStatementIsOutvotedTest(bool anotherChallenges, bool twice)
    {
        var made = Liars.Export("something else");
        var told = new ConcurrentDictionary<ProofFanOut, int>();
        foreach (var fanOut in twice ? new[] { ProofFanOut.CHALLENGES, ProofFanOut.RECHALLENGES } : [ProofFanOut.CHALLENGES])
        {
            Liars.Say<ProofChallengeRowData>(fanOut, (row, rows) =>
            {
                row.Export = (anotherChallenges ? rows.First(other => other.Key != row.Key).Export! : made).Clone();
                told.AddOrUpdate(fanOut, 1, (_, count) => count + 1);
            });
        }

        var run = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Is.Empty);
            Assert.That(Sent(run, ProofFanOut.CHALLENGES).Copies, Is.EqualTo(2));
            Assert.That(Sent(run, ProofFanOut.RECHALLENGES), Is.EqualTo((ProofRunWords.DISPUTE, Sent(run, ProofFanOut.RECHALLENGES).Packages, 3)));
            Assert.That(Sent(run, ProofFanOut.RECHALLENGES).Packages, Is.Positive, "three more were asked");
            Assert.That(told.Keys, Has.Count.EqualTo(twice ? 2 : 1), "on three machines the liar is one of any three");
            Assert.That(run.Summary("lies"), Is.EqualTo(told.Values.Sum()), "each time it was told");
            Assert.That(run.Summary("items_with_lies"), Is.Zero, "no row's own answer was a lie");
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.LIES, ProofRunWords.CHALLENGE_EXPORT_DISAGREE }));
        });
    }

    /// <summary>
    /// A machine that says it could not export a challenge, or whose answer never comes, gives no answer: three more are
    /// asked about what it was given, every row is as in an honest run, and no alarm is raised.
    /// </summary>
    /// <param name="arrives">Whether its answer comes, and says so.</param>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AnExporterThatHasNoAnswerCostsOnlyAnotherSendTest(bool arrives)
    {
        if (arrives)
            Liars.Say<ProofChallengeRowData>(ProofFanOut.CHALLENGES, (row, _) => row.Export = null);
        else
            Liars.In(ProofFanOut.CHALLENGES, _ => Task.FromResult<ProofResultBatchData?>(null));

        var run = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Is.Empty);
            Assert.That(Sent(run, ProofFanOut.RECHALLENGES).Packages, Is.Positive);
            Assert.That(run.Summary("lies") + run.Summary("disagreements"), Is.Zero);
            Assert.That(run.Alarms, Is.Empty);
        });
    }

    /// <summary>
    /// What a run cannot see. Both machines that were given a challenge return the export of another statement: no third
    /// one is asked, and the true proofs of that challenge are held to it. Alone, that costs those their verification: two
    /// honest confirmers refuse them, which is the alarm that always stands for an acceptance that was refused.
    /// </summary>
    [Test]
    public async Task TwoThatExportAnotherStatementTogetherAreBelievedTest()
    {
        var made = Liars.Export("something else");
        Liars.Say<ProofChallengeRowData>(ProofFanOut.CHALLENGES, (row, _) => row.Export = made.Clone(), together: true);

        var run = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Is.SubsetOf(new[] { "true item: ok accepted one_copy/1 refused:statement_mismatch unverified partial", "true item: ok accepted copies/3 refused:statement_mismatch unverified partial" }).And.Not.Empty);
            Assert.That(Sent(run, ProofFanOut.RECHALLENGES).Packages, Is.Zero, "two equal exports are what settles a challenge");
            Assert.That(run.Summary("lies") + run.Summary("disagreements"), Is.Zero);
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED }));
        });
    }

    /// <summary>
    /// The same with a lie about an item beside it: its checker accepts a false item with a proof of another statement, and
    /// the two that were given its challenge return that statement as the challenge's. Two honest confirmers then find the
    /// one to prove the other, and the false item is verified, with nothing raised for it: what two confirmers that lie
    /// together win as well (<see cref="TwoThatConfirmTogetherWhatIsNotConfirmedAreBelievedTest"/>). Where the sample takes
    /// the item, its checker is found out.
    /// </summary>
    [Test]
    public async Task TwoThatExportTheStatementAFalseItemProvesAreBelievedTest()
    {
        const string OTHER = "another statement";
        var honest = Host.Machine.Lean.Confirmation!;
        Host.Machine.Lean.Confirmation = request => IsOf(request.Solution, OTHER) && IsOf(request.Challenge, OTHER)
            ? ProofNodeLeanFake.Confirmed(request, ProofResultWords.ACCEPTED, ProofResultWords.COMPLETED)
            : honest(request);
        var made = Liars.Export(OTHER);
        Liars.Say<ProofChallengeRowData>(ProofFanOut.CHALLENGES, (row, _) => row.Export = made.Clone(), together: true);
        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, (row, _) =>
        {
            if (ProofRunHost.IsFalse(row.Row.Index))
                ProofRunLiars.Accept(row, Liars.Export(OTHER, $"made for item {row.Row.Index}"));
        });

        var run = await RunAsync(NoRechecks());

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Does.Contain("false item: ok accepted one_copy/1 confirmed verified complete"));
            Assert.That(run.Summary("lies") + run.Summary("disagreements"), Is.Zero);
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED }), "of the true items of those challenges, and of the false ones of the others");
        });
    }

    #endregion

    #region Confirmation Tests

    /// <summary>
    /// Every machine accepts the false items here, and an honest comparator refuses them. One that confirms them
    /// contradicts the other that was asked, three more are asked, and the refusal stands; the lie is counted.
    /// </summary>
    [Test]
    public async Task AConfirmationOfWhatIsNotConfirmedIsOutvotedTest()
    {
        Host.Machine.Lean.Judge = null;
        Liars.Say<ProofConfirmRowData>(ProofFanOut.CONFIRMATIONS, (row, _) => Confirm(row));

        var run = await RunAsync(NoRechecks());

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Is.EqualTo(new[] { REFUSED }));
            Assert.That(Settled(run), Does.Contain("refused dispute 3"), "where it lied, three more were asked");
            Assert.That(run.Summary("lies"), Is.GreaterThan(0));
            Assert.That(run.Summary("items_with_lies"), Is.InRange(1, run.Summary("lies")), "the items whose confirmation it lied in");
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.LIES, ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED }));
        });
    }

    /// <summary>The same the other way: three more machines are asked, the item is confirmed, and the lie is counted.</summary>
    [Test]
    public async Task ARefusalOfWhatIsConfirmedIsOutvotedTest()
    {
        Liars.Say<ProofConfirmRowData>(ProofFanOut.CONFIRMATIONS, (row, _) => Refuse(row));

        var run = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Is.Empty);
            Assert.That(Settled(run), Does.Contain("confirmed dispute 3"));
            Assert.That(run.Summary("lies"), Is.GreaterThan(0));
            Assert.That(run.Summary("items_with_lies"), Is.InRange(1, run.Summary("lies")), "the items whose confirmation it lied in");
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.LIES }));
        });
    }

    /// <summary>
    /// What a run cannot see. Both machines that were given a confirmation say the false item's export is confirmed:
    /// that is all a confirmation is, so the row is verified and complete, and nothing is counted or raised for it.
    /// Where only honest machines were asked the refusals stand. The two have a package with a false item in it: the
    /// last package of the run holds only true ones, and when it came back first they had nothing to lie about.
    /// </summary>
    [Test]
    public async Task TwoThatConfirmTogetherWhatIsNotConfirmedAreBelievedTest()
    {
        Host.Machine.Lean.Judge = null;
        Liars.Say<ProofConfirmRowData>(ProofFanOut.CONFIRMATIONS, (row, _) => Confirm(row), together: true, about: row => row.Result == ProofRunWords.REFUSED);

        var run = await RunAsync(NoRechecks());

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Is.EqualTo(new[] { "false item: ok accepted one_copy/1 confirmed verified complete", REFUSED }));
            Assert.That(run.Summary("lies") + run.Summary("disagreements"), Is.Zero);
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED }), "of the items the two were not asked about");
        });
    }

    /// <summary>
    /// The same the other way costs true items their verification: accepted, refused by two machines, not verified,
    /// with the alarm that always stands for an acceptance that was refused.
    /// </summary>
    [Test]
    public async Task TwoThatRefuseTogetherWhatIsConfirmedAreBelievedTest()
    {
        Liars.Say<ProofConfirmRowData>(ProofFanOut.CONFIRMATIONS, (row, _) => Refuse(row), together: true);

        var run = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Is.SubsetOf(new[] { "true item: ok accepted one_copy/1 refused:statement_mismatch unverified partial", "true item: ok accepted copies/3 refused:statement_mismatch unverified partial" }).And.Not.Empty,
            "as one machine said it, or as two more did where the sample took it");
            Assert.That(run.Summary("lies"), Is.Zero);
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED }));
        });
    }

    /// <summary>A machine that says it could not take the exports, or that its comparator crashed, gives no answer: three more are asked, and it is no lie.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public async Task AConfirmerThatHasNoAnswerCostsOnlyAnotherSendTest(bool refuses)
    {
        Liars.Say<ProofConfirmRowData>(ProofFanOut.CONFIRMATIONS, (row, _) =>
        {
            row.Result = "";
            row.Outcome = ProofResultWords.UNDETERMINED;
            row.Execution = refuses ? ProofResultWords.NONE : ProofResultWords.CRASHED;
            row.Refusal = refuses ? ProofResultWords.DOWNLOAD_FAILED : "";
        });

        var run = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Is.Empty);
            Assert.That(Settled(run), Does.Contain("confirmed dispute 3"));
            Assert.That(run.Summary("lies"), Is.Zero);
            Assert.That(run.Alarms, Is.Empty);
        });
    }

    #endregion

    #region Tools

    private static void Confirm(ProofConfirmRowData row)
    {
        row.Result = ProofRunWords.CONFIRMED;
        row.Outcome = ProofResultWords.ACCEPTED;
    }

    private static void Refuse(ProofConfirmRowData row)
    {
        row.Result = ProofRunWords.REFUSED;
        row.Outcome = ProofResultWords.STATEMENT_MISMATCH;
    }

    /// <summary>
    /// The options of a run in which every machine accepts the false items: a re-check would say the same, and only
    /// change the count of copies the rows rest on, so the samples take nothing.
    /// </summary>
    private static ProofCheckOptionsData NoRechecks()
    {
        return new ProofCheckOptionsData { RecheckRate = 0 };
    }

    /// <summary>Whether an export of the stand-in is of something.</summary>
    private static bool IsOf(ProofConfirmExport export, string what)
    {
        return File.ReadLines(export.Path).First().Contains("of " + what, StringComparison.Ordinal);
    }

    /// <summary>What a fan-out sent, as the integrity document says it.</summary>
    private static (string Round, int Packages, int Copies) Sent(ProofSettledRun run, ProofFanOut fanOut)
    {
        var sent = run.Integrity.GetProperty("fan_outs")[fanOut.Place];
        return (sent.GetProperty("round").GetString()!, sent.GetProperty("packages").GetInt32(), sent.GetProperty("copies").GetInt32());
    }

    /// <summary>How the rows' confirmations were settled, each way once.</summary>
    private static IEnumerable<string> Settled(ProofSettledRun run)
    {
        return run.Rows.Select(row => row.GetProperty("confirmation"))
            .Select(confirmation => $"{confirmation.GetProperty("result").GetString()} {confirmation.GetProperty("settled_by").GetString()} {confirmation.GetProperty("machines").GetInt32()}").Distinct();
    }

    #endregion
}
