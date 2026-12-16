using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean;

/// <summary>
/// How a process shows that it has imported the profile, without Lean: the question is one report command about a
/// constant of the controller's module and a theorem of the library, and only the report an environment with both
/// gives, with the question's nonce, shows them; the sign stands behind the last import line of the text a fresh
/// process is given, and leaves every other line as it was, in its place.
/// </summary>
[TestFixture]
public sealed class ProofLeanProbeTests
{
    #region Constants

    private const string NONCE = ProofLeanFixtures.NONCE;

    #endregion

    #region Question Tests

    [Test]
    public void TheQuestionIsOneCommandOfTheControllersModuleTest()
    {
        Assert.That(ProofLeanProbe.Question(), Is.EqualTo("#wit_proof_report WitProof.reportFormat Relator.bi_total_eq\n"));
        Assert.That(ProofLeanPrelude.Source(), Does.Contain("def reportFormat : String").And.Contain("namespace WitProof"), "the module defines the constant");
    }

    [Test]
    public void TheReportOfBothConstantsShowsThemTest()
    {
        Assert.That(ProofLeanProbe.IsShown(Said(_ => { }), NONCE), Is.True);
    }

    [TestCase(ProofPoolFixtures.SHOWN, true)]
    [TestCase(ProofPoolFixtures.NOT_SHOWN, false)]
    public void TheLoopsOwnAnswersAreToldApartTest(string name, bool shown)
    {
        var output = new ProofLeanOutput(ProofLeanProbe.QUESTION_LINE);
        var answer = ProofPoolReplProtocol.Read(ProofPoolFixtures.Answer(name), 0, output);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Kind, Is.EqualTo(ProofPoolReplKind.Answer));
            Assert.That(ProofLeanProbe.IsShown(output, NONCE), Is.EqualTo(shown));
        });
    }

    [TestCase("kind", "missing")]
    [TestCase("kind", "theorem")]
    [TestCase("challenge_kind", "missing")]
    [TestCase("challenge_kind", "definition")]
    [TestCase("name", "reportFormat")]
    [TestCase("nonce", "another")]
    [TestCase("format", "witproof-report/2")]
    public void AReportInOtherWordsShowsNothingTest(string member, string word)
    {
        Assert.That(ProofLeanProbe.IsShown(Said(members => members[member] = word), NONCE), Is.False);
    }

    [Test]
    public void AnythingBesideTheOneReportShowsNothingTest()
    {
        var silent = new ProofLeanOutput(ProofLeanProbe.QUESTION_LINE);
        var failed = new ProofLeanOutput(ProofLeanProbe.QUESTION_LINE);
        failed.Message("error", 1, 0, 1, "", "expected token");
        var besides = Said(_ => { });
        besides.Message("error", 1, 0, 1, "", "expected token");
        var twice = Said(_ => { });
        twice.Message("information", 1, 0, 1, "", Report(_ => { }));
        var unread = Said(_ => { });
        unread.Unread();
        var elsewhere = new ProofLeanOutput(ProofLeanProbe.QUESTION_LINE);
        elsewhere.Message("information", 2, 0, 2, "", Report(_ => { }));

        Assert.Multiple(() =>
        {
            foreach (var (name, output) in new[] { ("no answer", silent), ("an error", failed), ("an error beside the report", besides), ("two reports", twice), ("a message that cannot be read", unread), ("a report elsewhere", elsewhere) })
                Assert.That(ProofLeanProbe.IsShown(output, NONCE), Is.False, name);
        });
    }

    [Test]
    public void AWarningDoesNotHideTheReportTest()
    {
        var output = Said(_ => { });
        output.Message("warning", 1, 0, 1, "", "a linter's");

        Assert.That(ProofLeanProbe.IsShown(output, NONCE), Is.True);
    }

    #endregion

    #region Sign Tests

    [Test]
    public void TheSignStandsBehindTheLastImportLineAndEveryOtherLineIsTheItemsTest()
    {
        var item = ProofLeanFixtures.Item();

        var lines = ProofLeanProbe.Signed(item.Assembly.Text, item.ImportLines).Split('\n');
        var own = item.Assembly.Text.Split('\n');

        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Length.EqualTo(own.Length), "no line more");
            Assert.That(lines.Where((_, index) => index != item.ImportLines - 1), Is.EqualTo(own.Where((_, index) => index != item.ImportLines - 1)));
            Assert.That(lines[item.ImportLines - 1], Does.StartWith("import " + ProofLangPrelude.MODULE + " #print \"imported oo").And.EndWith("o\""));
            Assert.That(lines[item.ImportLines - 1], Has.Length.GreaterThan(ProofLeanProbe.SIGN_LENGTH), "longer than a buffer before a pipe");
            Assert.That(ProofPoolReplProtocol.Header(item) + ProofPoolReplProtocol.Body(item), Is.EqualTo(item.Assembly.Text), "a pooled process is asked the text without it");
        });
    }

    [Test]
    public void WhatTheSignSaysIsNoReportOfTheItemTest()
    {
        var item = ProofLeanFixtures.Item();
        var sign = ProofLeanFixtures.Message("information", item.ImportLines, 16, "imported " + new string('o', ProofLeanProbe.SIGN_LENGTH));

        var output = ProofLeanFixtures.Read(sign, ProofLeanFixtures.SorryWarning(), ProofLeanFixtures.Report());
        var result = ProofCheckClassifier.Classify(item, ProofLeanFixtures.Exited(0), output, NONCE);

        Assert.Multiple(() =>
        {
            Assert.That(output.Candidates, Is.EqualTo(1), "the item's report alone stands at its place");
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
        });
    }

    [TestCase("import A\nx\n", 1, "import A #print")]
    [TestCase("import A\nimport B\nx\n", 2, "import A\nimport B #print")]
    public void TheSignFollowsTheImportLinesTheTextWasSaidToHaveTest(string text, int importLines, string start)
    {
        Assert.That(ProofLeanProbe.Signed(text, importLines), Does.StartWith(start).And.EndWith("\"\nx\n"));
    }

    [TestCase("import A\nx\n", 0)]
    [TestCase("import A\nx\n", 3)]
    [TestCase("\nx\n", 1)]
    public void ATextWithoutItsImportLinesIsRefusedTest(string text, int importLines)
    {
        Assert.That(() => ProofLeanProbe.Signed(text, importLines), Throws.ArgumentException);
    }

    #endregion

    #region Tools

    /// <summary>The answer to the question, its report changed.</summary>
    private static ProofLeanOutput Said(Action<Dictionary<string, object?>> change)
    {
        var output = new ProofLeanOutput(ProofLeanProbe.QUESTION_LINE);
        output.Message("information", ProofLeanProbe.QUESTION_LINE, 0, ProofLeanProbe.QUESTION_LINE, "", Report(change));
        return output;
    }

    private static string Report(Action<Dictionary<string, object?>> change)
    {
        return ProofLeanFixtures.ReportText(members =>
        {
            members["name"] = ProofLeanProbe.OWN;
            members["kind"] = "definition";
            members["same_type"] = false;
            members["axioms"] = Array.Empty<string>();
            members["challenge"] = null;
            members["solution"] = null;
            change(members);
        });
    }

    #endregion
}
