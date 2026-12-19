using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// What the package's README says of the language layer is what the layer does: the text it
/// shows for its example is the text the assembler makes of that example, the lines it names
/// are the lines of the parts, and it lists every code and every refused word.
/// </summary>
[TestFixture]
public sealed class ProofLangReadmeTests
{
    #region Constants

    private const string README = "README.md";
    private const string MODEL = "OutWit.Controller.AI.Proof.Model";
    private const string CHALLENGE = "theorem two_mul_le (x : \u211d) (h : 0 \u2264 x) : x \u2264 2 * x := by sorry";
    private const string SOLUTION = "by linarith";

    #endregion

    #region Readme Tests

    [Test]
    public void TheReadmeShowsTheTextTheAssemblerMakesOfItsExampleTest()
    {
        var readme = Readme();
        var challenge = ProofLangSanitizer.Challenge(CHALLENGE);
        var solution = ProofLangSanitizer.Solution(challenge.Value!, SOLUTION);
        var item = ProofLangAssembler.Assemble(new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = 400_000 }, solution.Value!, [ProofLangSanitizer.Open("Real").Value!]);

        Assert.Multiple(() =>
        {
            Assert.That(readme, Does.Contain($"ProofLangSanitizer.Challenge(\"{CHALLENGE}\")").And.Contain($"ProofLangSanitizer.Solution(challenge.Value!, \"{SOLUTION}\")"), "the example is the one assembled here");
            Assert.That(readme, Does.Contain("new ProofLangHeader { Imports = [\"Mathlib\"], MaxHeartbeats = 400_000 }"), "with the header assembled here");
            Assert.That(readme, Does.Contain("```lean\n" + item.Text + "```"), "the text shown is the text made");
            Assert.That(readme, Does.Contain("the header is lines 1 to 4, the\nchallenge line 7, the head line 10, the solution line 11, the report line 12"));
            Assert.That((item.Header, item.Challenge, item.Head, item.Solution, item.Report),
                Is.EqualTo((new ProofLangSpan(1, 4), new ProofLangSpan(7, 7), new ProofLangSpan(10, 10), new ProofLangSpan(11, 11), new ProofLangSpan(12, 12))));
        });
    }

    [Test]
    public void TheReadmeListsEveryCodeEveryRefusedWordAndEveryBoundTest()
    {
        var readme = Readme();

        Assert.Multiple(() =>
        {
            foreach (var code in ProofRefusalCodes.All)
                Assert.That(readme, Does.Contain($"| `{code}` |"), "a code without its row");

            foreach (var attribute in ProofLangWords.ATTRIBUTES)
                Assert.That(readme, Does.Contain($"`{attribute}`"), "an attribute a text may use that the README does not name");

            foreach (var word in ProofLangWords.REFUSED.Concat(ProofLangWords.REFUSED_ATTRIBUTES).Concat(ProofLangHashCommands.ALL))
                Assert.That(readme, Does.Contain($"`{word}`"), "a refused word the README does not name");

            foreach (var option in ProofLangOptions.ALLOWED)
                Assert.That(readme, Does.Contain($"`{option}`"), "an option a text may set that the README does not name");

            foreach (var word in ProofLangTacticParameters.LINARITH.Concat(ProofLangTacticParameters.LINARITH_CODE).Concat(ProofLangTacticParameters.CONFIGURATIONS)
                         .Concat(ProofLangTacticParameters.FIELDS).Append(ProofLangTacticParameters.TACTIC_BUILDER))
                Assert.That(readme, Does.Contain($"`{word}`"), "a tactic or a parameter of the rule of tactic parameters that the README does not name");

            Assert.That(readme, Does.Contain(FormattableString.Invariant($"{ProofLangHashCommands.ALL.Count} entries")).And.Contain(FormattableString.Invariant($"{ProofLangOptions.ALLOWED.Count} options")));
            Assert.That(readme, Does.Contain(FormattableString.Invariant($"{ProofLangLimits.OPEN_BYTES:N0} bytes")));
            Assert.That(readme, Does.Contain(FormattableString.Invariant($"{ProofLangLimits.CHALLENGE_BYTES:N0} bytes"))
                .And.Contain(FormattableString.Invariant($"| {ProofLangLimits.SOLUTION_BYTES:N0} |"))
                .And.Contain(FormattableString.Invariant($"{ProofLangLimits.NAME_BYTES} bytes")));
            foreach (var name in new[] { ProofLangPrelude.MODULE, ProofLangPrelude.NAMESPACE, ProofLangPrelude.MEASURE, ProofLangPrelude.REPORT })
                Assert.That(readme, Does.Contain($"`{name}`"), "a name of the controller's own that the README does not name");

            Assert.That(readme, Does.Not.Contain("provisional").IgnoreCase, "the names of the controller's own are final");
            Assert.That(readme, Does.Contain("`AnEntryIsRefusedInEveryKindOfTextTest`"), "the README points to the test that refuses the controller's own commands");
            Assert.That(readme, Does.Contain(FormattableString.Invariant($"default of {ProofLangHeader.CHALLENGE_MAX_HEARTBEATS:N0} heartbeats")), "the README states the profile's budget of a challenge");
        });
    }

    #endregion

    #region Tools

    private static string Readme()
    {
        return File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), "Proof", MODEL, README)).Replace("\r\n", "\n");
    }

    #endregion
}
