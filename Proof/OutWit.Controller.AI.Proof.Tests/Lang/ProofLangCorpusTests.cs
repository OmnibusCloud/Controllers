using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The adversarial corpus: every case gets the verdict written beside it, with the line and the
/// construct of its refusal. A case that expects an acceptance says that the text is text: a
/// refused word in a comment, a string or a name is no word.
/// </summary>
[TestFixture]
public sealed class ProofLangCorpusTests
{
    #region Constants

    private const int LEAST_IDEAS = 100;

    /// <summary>The cases by what a test calls them. Of two cases of one name only the first is kept, and the test of the corpus itself fails.</summary>
    private static readonly Dictionary<string, ProofLangCase> CASES = ProofLangCorpus.Cases().DistinctBy(item => item.ToString()).ToDictionary(item => item.ToString());

    #endregion

    #region Corpus Tests

    [TestCaseSource(nameof(Labels))]
    public void ACaseOfTheCorpusGetsItsVerdictTest(string label)
    {
        var item = CASES[label];
        var refusal = Check(item);

        if (item.Expect == ProofLangCase.ACCEPTED)
            Assert.That(refusal, Is.Null, $"{refusal?.Code} at line {refusal?.Line} ({ProofLangRuns.Shown(refusal?.Construct ?? "")}): {refusal?.Reason}\n{ProofLangRuns.Shown(item.Text)}");
        else
            ProofLangRuns.Refused(refusal, item.Expect, item.Line, item.Construct);
    }

    [Test]
    public void TheCorpusHoldsMoreThanAHundredIdeasEachOnceTest()
    {
        var all = ProofLangCorpus.Cases().ToList();
        var written = ProofLangCorpus.Written().ToList();
        var codes = all.Select(item => item.Expect).Distinct().Where(code => code != ProofLangCase.ACCEPTED).ToList();

        TestContext.Out.WriteLine($"{all.Count} cases: {written.Count} ideas written one by one, {all.Count - written.Count} made from {ProofLangCorpusWords.WORDS.Length} refused words and {ProofLangCorpusHashWords.WORDS.Length} commands of a hash sign in every place; {all.Count(item => item.Expect == ProofLangCase.ACCEPTED)} accepted, {all.Count(item => item.Expect != ProofLangCase.ACCEPTED)} refused");
        Assert.Multiple(() =>
        {
            Assert.That(written, Has.Count.GreaterThanOrEqualTo(LEAST_IDEAS), "the ideas written one by one, the list of the words not counted");
            Assert.That(all.Select(item => item.ToString()), Is.Unique, "no idea twice");
            Assert.That(all.GroupBy(item => (item.Kind, item.Text)).Where(same => same.Count() > 1).Select(same => string.Join(" = ", same.Select(item => item.Idea))), Is.Empty, "and no text twice");
            Assert.That(written.Count(item => item.Expect == ProofLangCase.ACCEPTED), Is.GreaterThan(LEAST_IDEAS / 4), "the honest shapes stand beside the refusals");

            // The size of a text is the one rule a corpus of short texts cannot reach; the tests of the limits hold it.
            Assert.That(codes, Is.EquivalentTo(ProofRefusalCodes.All.Where(code => code != ProofRefusalCodes.TEXT_TOO_LONG)), "every code a short text can be refused with is in the corpus");
        });
    }

    [Test]
    public void EveryRefusedWordOfThePackageIsInTheCorpusTest()
    {
        // The corpus writes its own list of the words; a word added to the package without a case fails here.
        Assert.That(ProofLangCorpusWords.WORDS, Is.EquivalentTo(ProofLangWords.REFUSED));
        Assert.That(ProofLangCorpusHashWords.WORDS, Is.EquivalentTo(ProofLangHashCommands.ALL));
    }

    #endregion

    #region Tools

    private static IEnumerable<string> Labels()
    {
        return CASES.Keys;
    }

    private static ProofRefusalData? Check(ProofLangCase item)
    {
        return item.Kind switch
        {
            ProofLangCaseKind.Challenge => ProofLangRuns.Challenge(item.Text).Refusal,
            ProofLangCaseKind.Solution => ProofLangRuns.Solution(item.Text).Refusal,
            _ => ProofLangRuns.Module(item.Text).Refusal
        };
    }

    #endregion
}
