using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;

namespace OutWit.Controller.AI.Proof.Tests.Run;

/// <summary>
/// Machines that lie about a challenge's export or in a confirmation. One of them changes nothing a lab reads of an
/// item; two that were given the same confirmation and lie together are believed, and that is written down here.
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
    /// The two others give the same export and the items are held to theirs: every row is as in an honest run. The lie
    /// is counted, and two alarms say that a machine's export of a challenge is another than the rest's.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AChallengesExportOfAnotherStatementIsOutvotedTest(bool anotherChallenges)
    {
        var made = Liars.Export("something else");
        Liars.Say<ProofChallengeRowData>(ProofFanOut.CHALLENGES, (row, rows) => row.Export = (anotherChallenges ? rows.First(other => other.Key != row.Key).Export! : made).Clone());

        var run = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Is.Empty);
            Assert.That(run.Summary("lies"), Is.EqualTo(33), "one for each challenge");
            Assert.That(run.Summary("items_with_lies"), Is.Zero, "no row's own answer was a lie");
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.LIES, ProofRunWords.CHALLENGE_EXPORT_DISAGREE }));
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

    /// <summary>How the rows' confirmations were settled, each way once.</summary>
    private static IEnumerable<string> Settled(ProofSettledRun run)
    {
        return run.Rows.Select(row => row.GetProperty("confirmation"))
            .Select(confirmation => $"{confirmation.GetProperty("result").GetString()} {confirmation.GetProperty("settled_by").GetString()} {confirmation.GetProperty("machines").GetInt32()}").Distinct();
    }

    #endregion
}
