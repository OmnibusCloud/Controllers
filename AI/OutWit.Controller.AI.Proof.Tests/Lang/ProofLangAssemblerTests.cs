using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The one text a <c>check</c> item becomes: its shape, the lines of its parts, and that the
/// parts are the item's texts unchanged. The assembler takes a solution only as the sanitizer
/// accepted it, so nothing here hands it a text.
/// </summary>
[TestFixture]
public sealed class ProofLangAssemblerTests
{
    #region Constants

    private static readonly ProofLangHeader HEADER = new() { Imports = ["Mathlib"], Open = ["BigOperators", "Real"], MaxHeartbeats = 400_000 };

    #endregion

    #region Shape Tests

    [Test]
    public void ADeclarationIsAssembledAsItCameTest()
    {
        var assembly = ProofLangAssembler.Assemble(HEADER, ProofLangRuns.Solution(ProofLangRuns.DECLARATION).Value!, [ProofLangSanitizer.Open("Nat Finset").Value!]);

        Assert.Multiple(() =>
        {
            Assert.That(assembly.Text, Is.EqualTo(string.Join('\n',
                "import Mathlib",
                "import WitProof",
                "set_option maxHeartbeats 400000",
                "open BigOperators Real",
                "open Nat Finset",
                "namespace WitProofChallenge",
                "set_option maxHeartbeats 200000 in #wit_proof_measure \"challenge\" in",
                "theorem foo (n : Nat) : n + 0 = n := by sorry",
                "end WitProofChallenge",
                "#wit_proof_measure \"solution\" in",
                "theorem foo (n : Nat) : n + 0 = n := by simp",
                "#wit_proof_report foo WitProofChallenge.foo",
                "")));
            Assert.That(assembly.Header, Is.EqualTo(new ProofLangSpan(1, 5)));
            Assert.That(assembly.Challenge, Is.EqualTo(new ProofLangSpan(8, 8)));
            Assert.That(assembly.Head.IsEmpty, Is.True);
            Assert.That(assembly.Solution, Is.EqualTo(new ProofLangSpan(11, 11)));
            Assert.That(assembly.Report, Is.EqualTo(new ProofLangSpan(12, 12)));
        });
    }

    [Test]
    public void ABodyStandsBehindTheChallengesHeadOnLinesOfItsOwnTest()
    {
        var challenge = ProofLangRuns.Challenge("/-- The sum\nwith zero. -/\ntheorem A.foo (n : Nat) :\n    n + 0 = n := by\n  sorry -- to be proved").Value!;
        var solution = ProofLangSanitizer.Solution(challenge, "by\n  -- the simplifier knows it\n  simp\n").Value!;
        var assembly = ProofLangAssembler.Assemble(new ProofLangHeader { Imports = ["Mathlib", "Mathlib.Tactic"], MaxHeartbeats = 200_000 }, solution);

        Assert.Multiple(() =>
        {
            Assert.That(assembly.Text, Is.EqualTo(string.Join('\n',
                "import Mathlib",
                "import Mathlib.Tactic",
                "import WitProof",
                "set_option maxHeartbeats 200000",
                "namespace WitProofChallenge",
                "set_option maxHeartbeats 200000 in #wit_proof_measure \"challenge\" in",
                "/-- The sum",
                "with zero. -/",
                "theorem A.foo (n : Nat) :",
                "    n + 0 = n := by",
                "  sorry -- to be proved",
                "end WitProofChallenge",
                "#wit_proof_measure \"solution\" in",
                "/-- The sum",
                "with zero. -/",
                "theorem A.foo (n : Nat) :",
                "    n + 0 = n :=",
                "by",
                "  -- the simplifier knows it",
                "  simp",
                "#wit_proof_report A.foo WitProofChallenge.A.foo",
                "")));
            Assert.That(assembly.Header, Is.EqualTo(new ProofLangSpan(1, 4)));
            Assert.That(assembly.Challenge, Is.EqualTo(new ProofLangSpan(7, 11)));
            Assert.That(assembly.Head, Is.EqualTo(new ProofLangSpan(14, 17)));
            Assert.That(assembly.Solution, Is.EqualTo(new ProofLangSpan(18, 20)));
            Assert.That(assembly.Report, Is.EqualTo(new ProofLangSpan(21, 21)));
            Assert.That(assembly.Solution.Lines, Is.EqualTo(3));
            Assert.That(assembly.Solution.Contains(18) && assembly.Solution.Contains(20) && !assembly.Solution.Contains(17) && !assembly.Solution.Contains(21), Is.True);
            Assert.That(assembly.Head.Contains(0), Is.False);
            Assert.That(default(ProofLangSpan).Contains(0), Is.False, "a part a text has not holds no line");
        });
    }

    [Test]
    public void TheChallengeIsHeldToTheProfilesBudgetAndTheSolutionToTheItemsTest()
    {
        var solution = ProofLangRuns.Solution("by\n  simp").Value!;
        var budgets = new long[] { 1, 21, ProofLangHeader.CHALLENGE_MAX_HEARTBEATS, 400_000, 10_000_000 };
        var assemblies = budgets.Select(budget => ProofLangAssembler.Assemble(new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = budget }, solution)).ToList();
        var spans = assemblies.Select(assembly => (assembly.Header, assembly.Challenge, assembly.Head, assembly.Solution, assembly.Report)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(ProofLangHeader.CHALLENGE_MAX_HEARTBEATS, Is.EqualTo(200_000), "the profile's budget is Lean's default");
            Assert.That(spans.Distinct(), Has.Exactly(1).Items, "every part keeps its lines whatever the item's budget");
            for (var index = 0; index < budgets.Length; index++)
            {
                var assembly = assemblies[index];
                var lines = assembly.Text.Split('\n');
                Assert.That(lines[2], Is.EqualTo($"set_option maxHeartbeats {budgets[index]}"), "the item's budget stands before anything of the item");
                Assert.That(lines[assembly.Challenge.First - 2], Is.EqualTo("set_option maxHeartbeats 200000 in #wit_proof_measure \"challenge\" in"), "the challenge's command is under the profile's budget, set around its measuring command");
                Assert.That(lines[assembly.Challenge.Last + 1], Is.EqualTo("#wit_proof_measure \"solution\" in"), "the solution's command is under the item's budget");
                Assert.That(assembly.Text.Split("set_option maxHeartbeats ").Length - 1, Is.EqualTo(2), "two budgets and no more");
            }
        });
    }

    [Test]
    public void EveryPartsLinesAreThePartsTextUnchangedTest()
    {
        var challenges = new[] { ProofLangRuns.CHALLENGE, ProofLangRuns.CHALLENGE + "\n", "theorem foo :\r\n  True := by\r\n  sorry\r\n", "theorem foo : True :=\n\n  sorry\n\n\n", "-- a\n\n/-- b -/ theorem foo : True := sorry   " };
        var solutions = new[] { "by simp", "by\n  simp\n", "by\r\n  simp\r\n", "trivial\n\n\n", "theorem foo : True :=\n  trivial", "  by simp  ", "\n\nby simp", "lemma foo : True := by\n\n  trivial -- \u03b1 \ud83d\ude00\n" };

        foreach (var challengeText in challenges)
        {
            var challenge = ProofLangRuns.Challenge(challengeText).Value!;
            foreach (var solutionText in solutions)
            {
                var solution = ProofLangSanitizer.Solution(challenge, solutionText);
                Assert.That(solution.IsAccepted, Is.True, solution.Refusal?.Reason);
                var assembly = ProofLangAssembler.Assemble(HEADER, solution.Value!);

                Assert.Multiple(() =>
                {
                    Assert.That(Lines(assembly, assembly.Challenge), Is.EqualTo(Ended(challengeText)));
                    Assert.That(Lines(assembly, assembly.Solution), Is.EqualTo(Ended(solutionText)));
                    Assert.That(assembly.Head.IsEmpty, Is.EqualTo(solution.Value!.IsDeclaration));
                    if (!assembly.Head.IsEmpty)
                        Assert.That(Lines(assembly, assembly.Head), Is.EqualTo(challengeText[..challenge.HeadLength] + "\n"));

                    Assert.That(Lines(assembly, assembly.Report), Is.EqualTo("#wit_proof_report foo WitProofChallenge.foo\n"));
                    Assert.That(assembly.Text, Does.EndWith("\n").And.StartWith("import Mathlib\nimport WitProof\nset_option maxHeartbeats 400000\nopen BigOperators Real\nnamespace WitProofChallenge\n"));
                    Assert.That(assembly.Report.Last, Is.EqualTo(assembly.Text.Count(character => character == '\n')), "the report is the last line");
                    Assert.That(ProofLangAssembler.Assemble(HEADER, solution.Value!).Text, Is.EqualTo(assembly.Text), "the same inputs give the same text");
                });
            }
        }
    }

    [Test]
    public void TheControllersOwnNamesAreTheOnesOfOneClassTest()
    {
        var assembly = ProofLangAssembler.Assemble(HEADER, ProofLangRuns.Solution("by simp").Value!);
        var own = assembly.Text.Split('\n').Where((_, index) => index + 1 > assembly.Header.Last && !assembly.Challenge.Contains(index + 1) && !assembly.Head.Contains(index + 1) && !assembly.Solution.Contains(index + 1));

        Assert.Multiple(() =>
        {
            Assert.That(string.Join('\n', own), Does.Contain($"namespace {ProofLangPrelude.NAMESPACE}\nset_option maxHeartbeats {ProofLangHeader.CHALLENGE_MAX_HEARTBEATS} in {ProofLangPrelude.MEASURE} \"{ProofLangPrelude.CHALLENGE}\" in\nend {ProofLangPrelude.NAMESPACE}\n{ProofLangPrelude.MEASURE} \"{ProofLangPrelude.SOLUTION}\" in\n{ProofLangPrelude.REPORT} foo {ProofLangPrelude.NAMESPACE}.foo"));
            Assert.That(assembly.Text, Does.Contain($"import {ProofLangPrelude.MODULE}\n"));

            // The commands of the controller are commands behind a hash sign: a solution cannot hold them, nor close the namespace.
            Assert.That(ProofLangRuns.Solution($"by simp\n{ProofLangPrelude.REPORT} foo foo").Refusal!.Code, Is.EqualTo(ProofRefusalCodes.COMMAND_NOT_ALLOWED));
            Assert.That(ProofLangRuns.Solution($"by simp\n{ProofLangPrelude.MEASURE} \"solution\" in").Refusal!.Code, Is.EqualTo(ProofRefusalCodes.COMMAND_NOT_ALLOWED));
            Assert.That(ProofLangRuns.Solution($"by simp\nend {ProofLangPrelude.NAMESPACE}").Refusal!.Code, Is.EqualTo(ProofRefusalCodes.COMMAND_NOT_ALLOWED));
            Assert.That(ProofLangRuns.Solution($"by simp\nimport {ProofLangPrelude.MODULE}").Refusal!.Code, Is.EqualTo(ProofRefusalCodes.COMMAND_NOT_ALLOWED));
        });
    }

    #endregion

    #region Input Tests

    [Test]
    public void TheHeaderIsTheControllersOwnDataAndHeldToBeNamesTest()
    {
        var solution = ProofLangRuns.Solution("by simp").Value!;

        Assert.Multiple(() =>
        {
            Assert.That(() => ProofLangAssembler.Assemble(null!, solution), Throws.ArgumentNullException);
            Assert.That(() => ProofLangAssembler.Assemble(HEADER, null!), Throws.ArgumentNullException);
            Assert.That(() => ProofLangAssembler.Assemble(new ProofLangHeader { Imports = ["Mathlib"] }, solution), Throws.InstanceOf<ArgumentOutOfRangeException>(), "a budget of 0 is no budget: Lean reads it as none");
            Assert.That(() => ProofLangAssembler.Assemble(new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = -1 }, solution), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => ProofLangAssembler.Assemble(new ProofLangHeader { Imports = ["Mathlib\nrun_cmd x"], MaxHeartbeats = 1 }, solution), Throws.ArgumentException);
            Assert.That(() => ProofLangAssembler.Assemble(new ProofLangHeader { Imports = ["Mathlib"], Open = ["Nat in"], MaxHeartbeats = 1 }, solution), Throws.ArgumentException);
            Assert.That(() => ProofLangAssembler.Assemble(new ProofLangHeader { Imports = ["Mathlib"], Open = ["in"], MaxHeartbeats = 1 }, solution), Throws.ArgumentException);
            Assert.That(ProofLangAssembler.Assemble(new ProofLangHeader { MaxHeartbeats = 1 }, solution).Header, Is.EqualTo(new ProofLangSpan(1, 2)), "no import of the profile: the controller's module and the budget");
            Assert.That(ProofLangAssembler.Assemble(HEADER, solution, []).Text, Is.EqualTo(ProofLangAssembler.Assemble(HEADER, solution).Text), "no entry of the item: no line for them");
        });
    }

    [Test]
    public void OnlyWhatTheSanitizerAcceptedCanBeAssembledTest()
    {
        // The types say it: a solution, a challenge and a name are made by the sanitizer and by nothing else.
        var made = new[] { typeof(ProofLangSolution), typeof(ProofLangChallenge), typeof(ProofLangName), typeof(ProofLangOpen), typeof(ProofLangModule), typeof(ProofLangAssembly), typeof(ProofLangResult<ProofLangSolution>) };

        Assert.Multiple(() =>
        {
            foreach (var type in made)
            {
                Assert.That(type.GetConstructors(), Is.Empty, $"{type.Name} has no public constructor");
                Assert.That(type.IsSealed, Is.True, $"{type.Name} cannot be derived from");
                Assert.That(type.GetProperties().Where(property => property.CanWrite), Is.Empty, $"{type.Name} cannot be changed");
            }

            var parameters = typeof(ProofLangAssembler).GetMethod(nameof(ProofLangAssembler.Assemble))!.GetParameters();
            Assert.That(parameters.Select(parameter => parameter.ParameterType), Is.EqualTo(new[] { typeof(ProofLangHeader), typeof(ProofLangSolution), typeof(IReadOnlyList<ProofLangOpen>) }), "no text among what the assembler takes");
        });
    }

    #endregion

    #region Tools

    /// <summary>The lines of a part of an assembled text, each with its line feed.</summary>
    private static string Lines(ProofLangAssembly assembly, ProofLangSpan part)
    {
        return string.Concat(assembly.Text.Split('\n').Skip(part.First - 1).Take(part.Lines).Select(line => line + "\n"));
    }

    /// <summary>A text with a line feed behind it when it does not end with one: what its lines are in an assembled text.</summary>
    private static string Ended(string text)
    {
        return text.EndsWith('\n') ? text : text + "\n";
    }

    #endregion
}
