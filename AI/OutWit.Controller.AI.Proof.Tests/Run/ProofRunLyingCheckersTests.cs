using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Run;

/// <summary>
/// Machines that lie about the items they check. An acceptance needs an export that two other machines confirm; a
/// rejection is looked at again by chance, and what a lab can and cannot see of it is written down here.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofRunLyingCheckersTests : ProofRunLyingTestBase
{
    #region Constants

    private const string UNCONFIRMED = "false item: ok accepted one_copy/1 refused:statement_mismatch unverified partial";

    #endregion

    #region Acceptance Tests

    /// <summary>
    /// The row keeps the machine's word and says beside it that two others refused its export: it is not verified, no
    /// metric counts it, and the run raises an alarm. Nobody is called a liar: the two judged an export, not the item.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task AFalseProofAcceptedWithAnExportOfAnotherStatementIsNotVerifiedTest(bool anotherItems)
    {
        var made = Liars.Export("something else");
        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, (row, rows) =>
        {
            if (ProofRunHost.IsFalse(row.Row.Index))
                ProofRunLiars.Accept(row, anotherItems ? rows.First(other => other.Export != null && other.Row.Index / ATTEMPTS != row.Row.Index / ATTEMPTS).Export! : made);
        });

        var run = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Is.EqualTo(new[] { UNCONFIRMED }));
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED }));
            Assert.That(run.Summary("lies"), Is.Zero);
        });
    }

    /// <summary>
    /// What a run cannot see. The export proves the very statement the item is an attempt at, so two honest machines
    /// confirm it; that the item's own text is that proof rests on the one machine that checked it. The row is
    /// verified and complete, and no alarm is raised.
    /// </summary>
    [Test]
    public async Task AFalseProofAcceptedWithTheProofOfAnotherAttemptIsVerifiedTest()
    {
        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, (row, rows) =>
        {
            if (ProofRunHost.IsFalse(row.Row.Index))
                ProofRunLiars.Accept(row, rows.First(other => other.Export != null && other.Row.Index / ATTEMPTS == row.Row.Index / ATTEMPTS).Export!);
        });

        var run = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Is.EqualTo(new[] { "false item: ok accepted one_copy/1 confirmed verified complete" }));
            Assert.That(run.Alarms, Is.Empty);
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
    /// A rejection the sample takes is asked of two others, they accept, three more are asked, and the row is accepted
    /// and verified like any other; the lie is counted, and an alarm raised. One outside the sample stands: the row
    /// says rejected on one machine's word, <c>partial</c>. With the sample off nothing tells a lab that it was lied to.
    /// </summary>
    /// <param name="rate">The share of the rejected items that is checked again.</param>
    /// <param name="least">The fewest lies that stand.</param>
    /// <param name="most">The most.</param>
    /// <param name="found">Whether any is found out.</param>
    [TestCase(1.0, 0, 0, true)]
    [TestCase(0.02, 1, 40, true)]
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
            Assert.That(run.Summary("disputes_resolved"), Is.EqualTo(run.Summary("items_with_lies")));
            Assert.That(run.Alarms, Is.EqualTo(found ? [ProofRunWords.LIES] : Array.Empty<string>()));
        });
    }

    /// <summary>
    /// Two that are asked again about one sample and both repeat the first one's lie settle it as two honest machines
    /// would: rejected, by two machines, complete. Three have to lie about one item for that.
    /// </summary>
    [Test]
    public async Task ThreeThatRejectATrueProofTogetherAreBelievedTest()
    {
        static void Lie(ProofCheckRowData row, IReadOnlyList<ProofCheckRowData> _)
        {
            if (row.Export != null)
                ProofRunLiars.Reject(row);
        }

        Liars.Say<ProofCheckRowData>(ProofFanOut.ITEMS, Lie);
        Liars.Say<ProofCheckRowData>(ProofFanOut.RECHECKS, Lie, together: true);

        var run = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(Say(run), Does.Contain("true item: ok rejected copies/3 none none complete"));
            Assert.That(run.Summary("lies"), Is.Zero);
            Assert.That(run.Alarms, Is.Empty);
        });
    }

    #endregion
}
