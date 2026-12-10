using OutWit.Controller.AI.Proof.Live.Documents;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Live.Tests.Mock;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Live.Tests.Documents;

[TestFixture]
public sealed class ProofLiveFolderCheckTests
{
    #region Fields

    private string m_folder = null!;

    #endregion

    #region Setup

    [SetUp]
    public void Setup()
    {
        m_folder = ProofLiveFixtures.Folder();
    }

    [TearDown]
    public void TearDown()
    {
        ProofLiveFixtures.Remove(m_folder);
    }

    #endregion

    #region Honest Tests

    [Test]
    public void TheDocumentsOfARealCheckRunHoldTest()
    {
        var output = new StringWriter();
        var verdict = Check(output).Check(ProofLiveFixtures.CHECK, ProofLiveDocuments.RUN);

        Assert.That(verdict.Holds, Is.True, output.ToString());
        Assert.That(verdict.Leaks, Is.Empty);
        Assert.That(output.ToString(), Does.Contain("the documents agree with each other").And.Not.Contain(ProofLiveGuard.LOUD));
    }

    [Test]
    public void TheDocumentsOfARealReplayHoldTest()
    {
        var output = new StringWriter();
        var verdict = Check(output).Check(ProofLiveFixtures.REPLAY, ProofLiveDocuments.REPLAY);

        Assert.That(verdict.Holds, Is.True, output.ToString());
        Assert.That(verdict.IsReplay, Is.True);
        Assert.That(output.ToString(), Does.Not.Contain(ProofLiveGuard.LOUD));
    }

    #endregion

    #region Refusal Tests

    [Test]
    public void AReportThatCountsOtherRowsIsAViolationOfTheValidatorTest()
    {
        var copy = ProofLiveFixtures.Copy(ProofLiveFixtures.CHECK, m_folder);
        ProofLiveFixtures.Replace(Path.Combine(copy, ProofLiveDocuments.REPORT.File), "\"verdicts\":{\"accepted\":3", "\"verdicts\":{\"accepted\":4");

        var output = new StringWriter();
        var verdict = Check(output).Check(copy, ProofLiveDocuments.RUN);

        Assert.That(verdict.Holds, Is.False);
        Assert.That(verdict.Invalid, Is.Empty, "the report holds to its schema all the same");
        Assert.That(verdict.Violations, Has.Some.StartWith(ProofDocumentsValidator.REPORT_COUNTS));
        Assert.That(output.ToString(), Does.Contain("THE DOCUMENTS DO NOT AGREE"));
    }

    [Test]
    public void ACertificateThatClaimsTwoKernelsWhereOneSettledIsAViolationTest()
    {
        var copy = ProofLiveFixtures.Copy(ProofLiveFixtures.REPLAY, m_folder);
        ProofLiveFixtures.Replace(Path.Combine(copy, ProofLiveDocuments.CERTIFICATE.File), "\"outcome\":\"accepted\",\"machines_agreed\":2}]}", "\"outcome\":\"undetermined\",\"machines_agreed\":0}]}");

        var verdict = Check(new StringWriter()).Check(copy, ProofLiveDocuments.REPLAY);

        Assert.That(verdict.Holds, Is.False);
        Assert.That(verdict.Violations, Has.Some.StartWith(ProofDocumentsValidator.TWO_KERNELS));
    }

    [Test]
    public void AMissingDocumentIsSaidAndNothingIsValidatedTest()
    {
        var copy = ProofLiveFixtures.Copy(ProofLiveFixtures.CHECK, m_folder);
        File.Delete(Path.Combine(copy, ProofLiveDocuments.INTEGRITY.File));

        var output = new StringWriter();
        var verdict = Check(output).Check(copy, ProofLiveDocuments.RUN);

        Assert.That(verdict.Missing, Is.EqualTo(new[] { ProofLiveDocuments.INTEGRITY.File }));
        Assert.That(verdict.Violations, Is.Empty);
        Assert.That(output.ToString(), Does.Contain("IS NOT THERE"));
    }

    [Test]
    public void ADocumentThatNamesAMachineIsALeakSaidByItsPlaceTest()
    {
        var copy = ProofLiveFixtures.Copy(ProofLiveFixtures.CHECK, m_folder);
        ProofLiveFixtures.Replace(Path.Combine(copy, ProofLiveDocuments.RESULTS.File), "\"message\":\"\"", "\"message\":\"from LAB-BOX-07\"");

        var output = new StringWriter();
        var verdict = Check(output).Check(copy, ProofLiveDocuments.RUN);

        Assert.That(verdict.Leaks, Has.Count.EqualTo(1));
        Assert.That(output.ToString(), Does.Contain(ProofLiveGuard.LOUD + "LEAK: results.jsonl line 1 $.message").And.Not.Contain("LAB-BOX-07"));
    }

    #endregion

    #region Tools

    /// <summary>The check as the tool makes it: its lines through the tool's guard.</summary>
    private static ProofLiveFolderCheck Check(TextWriter output)
    {
        var leaks = new ProofLiveLeaks(["LAB-BOX-07"]);
        return new ProofLiveFolderCheck(new ProofLiveGuard(output, leaks), leaks);
    }

    #endregion
}
