using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// What follows from what the machines said of a confirmation, and of a challenge's export, case by case beside the
/// one that must go the other way. The answers are written short (<see cref="ProofRunRecords"/>).
/// </summary>
[TestFixture]
public sealed class ProofConfirmRulingTests
{
    #region Confirmation Tests

    // Two machines, then three for each pair of blobs (separated by a bar): whether the first two leave it open, then result, code, settled by, copies asked, machines, lies.
    [TestCase("y y", null, "settled confirmed  copies 2 2 0")]
    [TestCase("s s", null, "settled refused statement_mismatch copies 2 2 0")]
    [TestCase("y? y?", null, "settled unavailable   2 0 0", TestName = "{m}(two answers without a package may be one machine's)")]
    [TestCase("y y?", null, "settled unavailable   2 1 0", TestName = "{m}(nor is one that is bound beside one that is not)")]
    [TestCase("y", null, "open unavailable   2 1 0", TestName = "{m}(one machine is never enough)")]
    [TestCase("y", "y", "open unavailable   5 1 0", TestName = "{m}(nor the same one asked again)")]
    [TestCase("y", "y y y", "open confirmed  dispute 5 3 0")]
    [TestCase("y s", "y y s", "open confirmed  dispute 5 2 2")]
    [TestCase("y s", "s s s", "open refused statement_mismatch dispute 5 3 1")]
    [TestCase("y s", "y s", "open disputed   5 0 0")]
    [TestCase("y s", "", "open disputed   5 0 0")]
    [TestCase("k s", "k k", "open refused kernel_rejected dispute 5 2 1", TestName = "{m}(another reason is another answer)")]
    [TestCase("y t", "y y", "open confirmed  dispute 5 2 0", TestName = "{m}(a comparator that did not complete is no answer)")]
    [TestCase("t t", "t t t", "open unavailable   5 0 0")]
    [TestCase("", "", "open unavailable   5 0 0")]
    [TestCase("y y y +", "y y y", "open confirmed  dispute 5 3 0")]
    [TestCase("w w", "y y y", "open confirmed  dispute 5 3 0")]
    [TestCase("j j", null, "settled refused statement_mismatch copies 2 2 0", TestName = "{m}(an export the pre-check refuses is refused)")]
    [TestCase("j s", null, "settled refused statement_mismatch copies 2 2 0", TestName = "{m}(the pre-check and the comparator say the same of an export without the theorem)")]
    [TestCase("y j", "j j j", "open refused statement_mismatch dispute 5 3 1", TestName = "{m}(a confirmation of an export the pre-check refuses is outvoted)")]
    [TestCase("j w", "j j j", "open refused statement_mismatch dispute 5 3 0", TestName = "{m}(the machine's memory is still no answer)")]
    [TestCase("j d", "j j j", "open refused statement_mismatch dispute 5 3 0", TestName = "{m}(nor the blobs)")]
    [TestCase("j", null, "open unavailable   2 1 0", TestName = "{m}(one machine's refusal is never enough)")]
    [TestCase("d d", "y y y | d d d", "open confirmed  dispute 8 3 0", TestName = "{m}(one pair of blobs that can be taken is enough)")]
    [TestCase("d d", "y y y | s s s", "open disputed   8 0 0", TestName = "{m}(two pairs that settle otherwise are a dispute)")]
    [TestCase("y d", "y? y? y?", "open unavailable   5 1 0")]
    [TestCase("y s", "y y? y?", "open disputed   5 0 0", TestName = "{m}(one bound of three is one machine)")]
    [TestCase("y s", "y y y?", "open confirmed  dispute 5 2 1")]
    public void AConfirmationSettlesFromItsAnswersTest(string first, string? again, string expected)
    {
        var ruling = ProofConfirmRuling.Of(ProofRunRecords.Confirm(first), again == null ? [] : [.. again.Split('|').Select(ProofRunRecords.Confirm)]);
        var result = ruling.Result;

        Assert.That($"{(ruling.IsOpen ? "open" : "settled")} {result.Result} {result.Code} {result.SettledBy} {result.Copies} {result.Machines} {ruling.Lies}", Is.EqualTo(expected));
    }

    [TestCase("y d", true)]
    [TestCase("d d", true)]
    [TestCase("y j", false, TestName = "{m}(the pre-check judges the bytes: other blobs of them are no better)")]
    [TestCase("y w", false)]
    [TestCase("y t", false)]
    public void OtherBlobsAreSentWhenTheTwoCouldNotBeTakenTest(string first, bool others)
    {
        Assert.That(ProofConfirmRuling.Of(ProofRunRecords.Confirm(first), []).Records, Is.EqualTo(others));
    }

    // Two machines, then three: whether the item goes to the reviews.
    [TestCase("j j", null, true)]
    [TestCase("y j", "j j j", true)]
    [TestCase("y j", "j j y", true, TestName = "{m}(two of the three are enough)")]
    [TestCase("j w", "j j j", true)]
    [TestCase("j d", "j j t", true)]
    [TestCase("s s", null, false, TestName = "{m}(the comparator's refusal can be the item's own matter)")]
    [TestCase("k k", null, false)]
    [TestCase("j s", null, false, TestName = "{m}(one machine's pre-check is not two)")]
    [TestCase("y j", "j s s", false, TestName = "{m}(nor are two rounds' one each)")]
    [TestCase("j? j?", null, false, TestName = "{m}(two answers without a package may be one machine's)")]
    [TestCase("j", null, false, TestName = "{m}(one machine's refusal settles nothing)")]
    [TestCase("y j", "y y j", false, TestName = "{m}(a confirmation that settled otherwise)")]
    [TestCase("y j", "y j", false, TestName = "{m}(or not at all)")]
    public void AnExportTwoMachinesRefusedAtThePrecheckSendsItsItemToTheReviewsTest(string first, string? again, bool reviewed)
    {
        var ruling = ProofConfirmRuling.Of(ProofRunRecords.Confirm(first), again == null ? [] : [ProofRunRecords.Confirm(again)]);
        Assert.That(ruling.IsRefusedAtPrecheck, Is.EqualTo(reviewed));
    }

    #endregion

    #region Challenge Tests

    // Two machines, then three: whether the first two leave it open, then what is settled, how many blobs of it there are, whether two answers differ, lies.
    [TestCase("e1 e1", null, "settled e1 2 False 0")]
    [TestCase("c c", null, "settled error 0 False 0", TestName = "{m}(a challenge both find an error in has no export)")]
    [TestCase("e1? e1?", null, "settled nothing 0 False 0", TestName = "{m}(two answers without a package may be one machine's, and three more would be no better)")]
    [TestCase("e1 e1?", null, "settled nothing 0 False 0")]
    [TestCase("e1", null, "open nothing 0 False 0", TestName = "{m}(one machine is never enough)")]
    [TestCase("e1", "e1", "open nothing 0 False 0", TestName = "{m}(nor the same one asked again)")]
    [TestCase("e1", "e1 e1 e1", "open e1 4 False 0", TestName = "{m}(one lost costs another round and nothing else)")]
    [TestCase("e1 t", "e1 e1 e1", "open e1 4 False 0")]
    [TestCase("e1 e-", "e1 e1 e1", "open e1 4 False 0", TestName = "{m}(an export that could not be made is no answer)")]
    [TestCase("e1 e2", null, "open nothing 0 True 0")]
    [TestCase("e1 e2", "e1 e1 e2", "open e1 3 True 2", TestName = "{m}(one wrong in both rounds is outvoted, and each is counted)")]
    [TestCase("e1 e2", "e1 e1 e1", "open e1 4 True 1", TestName = "{m}(one wrong in the first is counted and costs nothing)")]
    [TestCase("e1 e2", "e2 e1 t", "open nothing 0 True 0", TestName = "{m}(two rounds' one each are not two machines)")]
    [TestCase("e1 e2", "e2", "open nothing 0 True 0", TestName = "{m}(a lie told again by the one machine that answers settles nothing)")]
    [TestCase("e1 e2", "e1 e2", "open nothing 0 True 0")]
    [TestCase("e1 e2", "e1 e2 e3", "open nothing 0 True 0")]
    [TestCase("e1 e2", "e1? e1? e1?", "open nothing 0 True 0")]
    [TestCase("e1 c", "e1 e1 c", "open e1 3 True 2")]
    [TestCase("e1 e1 e1 +", "e1 e1 e1", "open e1 6 False 0", TestName = "{m}(more than were asked for are asked again)")]
    [TestCase("e2 e2 e2 +", "e1 e1 e1", "open e1 3 True 3", TestName = "{m}(however much alike they are)")]
    [TestCase("e1 e1 e1 +", "!surplus", "open nothing 0 False 0", TestName = "{m}(and more again are no answer)")]
    [TestCase("e- e-", "e- e- e-", "open nothing 0 False 0")]
    [TestCase("", "e1 e1 t", "open e1 2 False 0")]
    [TestCase("", "", "open nothing 0 False 0")]
    public void AChallengeSettlesFromItsAnswersTest(string first, string? again, string expected)
    {
        var ruling = ProofChallengeRuling.Of(ProofRunRecords.Challenge(first), again == null ? null : ProofRunRecords.Challenge(again));
        var settled = ruling.Settled switch
        {
            null => "nothing",
            "" => "error",
            _ => new[] { "e1", "e2", "e3" }.Single(word => ProofRunRows.Digest($"challenge {word[1..]}") == ruling.Settled)
        };

        Assert.That($"{(ruling.IsOpen ? "open" : "settled")} {settled} {ruling.Agreed.Count} {ruling.IsDisagreed} {ruling.Lies}", Is.EqualTo(expected));
        Assert.That(ruling.Agreed.Select(copy => copy.Challenge!.Export!.Sha256), Is.All.EqualTo(ruling.Settled));
    }

    #endregion
}
