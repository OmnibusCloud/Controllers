using System.Diagnostics;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// A mutation fuzz with a fixed seed: honest challenges, solutions and modules with tokens
/// dropped, doubled, repeated and swapped, and pieces of a hostile alphabet put in. Whatever
/// comes out is an acceptance or a refusal with a code of the contract; nothing is thrown; the
/// tokens of the lexer are the text; the same text gives the same outcome.
/// <para>
/// Of every accepted text more is held, by a reading that is not the sanitizer's own: a search
/// of the text, with comments and strings blanked, finds no refused word; an accepted solution
/// is one command, or none when it is a body; and it can be assembled.
/// </para>
/// </summary>
[TestFixture]
public sealed class ProofLangFuzzTests
{
    #region Constants

    private const int SEED = 20261201;
    private const int ROUNDS = 24_000;
    private const int MOST_CHANGES = 5;

    /// <summary>Limits low enough for a changed seed to pass them.</summary>
    private static readonly ProofLangLimits LIMITS = new() { MaxChallengeBytes = 400, MaxSolutionBytes = 700, MaxModuleBytes = 700 };

    private static readonly string[] CHALLENGES =
    [
        "theorem foo (n : Nat) : n + 0 = n := by sorry",
        "/-- A sum. -/\ntheorem foo (x y : Nat) (h : x \u2264 y) :\n    x + 0 \u2264 y := by\n  sorry -- open\n"
    ];

    private static readonly string[] SOLUTIONS =
    [
        "theorem foo (n : Nat) : n + 0 = n := by\n  simp [Nat.add_zero] -- done\n",
        "by\n  intro h\n  have h' : x.1 \u2264 2 := by omega\n  exact \u27e8h', fun y => (f y).2\u27e9\n",
        "lemma foo (n : Nat) : n + 0 = n := by\n  open Nat in\n  set_option linter.unusedVariables false in\n  rw [show (2 : Nat) = 1 + 1 from rfl, s.card_eq \"a b\"]\n  /- note /- nested -/ -/\n  exact f '\"' x\u207b\u00b9 r#\"raw \" text\"#\n",
        "Nat.add_zero n"
    ];

    private static readonly string[] MODULES =
    [
        "import Mathlib\nimport Statements\n\nnamespace A\n/-- A definition. -/\nnoncomputable def f (x : Nat) : Nat := x + 1\ntheorem a : f 0 = 1 := sorry\nsection S\nvariable (n : Nat)\ntheorem b.c : n = n := by sorry\nend S\nend A\n",
        "universe u\nopen Nat\ntheorem a (x : Nat) : x = x := sorry\n",
        "module\n\npublic import Mathlib\n\n@[expose] public noncomputable section\n\nopen Nat in\n@[simp] def f (x : Nat) : Nat := x\nset_option linter.unusedVariables false in\nnotation3 \"dist_{\" x \"}\" => f x\n"
        + "attribute [local instance, reducible] f\ntheorem a : dist_{0} = 0 := sorry\n"
    ];

    /// <summary>What a name goes on with: a refused word in front of one of these is a part of a name.</summary>
    private const string NAME_REST = @"[\w'!?]";

    /// <summary>
    /// A refused word where Lean reads a word: not behind a character of a name or a dot, not
    /// before one, nor before a dot that a part of a name follows.
    /// </summary>
    private static readonly Regex REFUSED_WORD = new(
        @"(?<![\w'!?.])(?:run_cmd|run_elab|run_meta|run_tac|by_elab|elab|elab_rules|macro|macro_rules|syntax|notation|infix|infixl|infixr|prefix|postfix|notation3|initialize|builtin_initialize|axiom|unsafe|import|include_str|bv_decide\?|bv_decide|bv_check|idbg|by_elabq|run_tacq)(?!" + NAME_REST + @"|\.[A-Za-z_])"
        + @"|(?<![\w'!?.])(?:eval|html|jsx)%"
        + "|(?:" + string.Join('|', ProofLangCorpusHashWords.WORDS.OrderByDescending(word => word.Length).Select(Regex.Escape)) + ")",
        RegexOptions.CultureInvariant);

    /// <summary>The keywords that start a command wherever they stand, by the same reading.</summary>
    private static readonly Regex COMMAND_WORD = new(
        @"(?<![\w'!?.])(?:theorem|lemma|def|instance|example|end|namespace|section|variable|universe|attribute|unlock_limits)(?!" + NAME_REST + @"|\.[A-Za-z_])",
        RegexOptions.CultureInvariant);

    private static readonly Regex GUILLEMETS = new("\u00ab[^\u00bb]*\u00bb", RegexOptions.CultureInvariant);

    #endregion

    #region Fuzz Tests

    [Test]
    public void AChangedTextIsAcceptedOrRefusedByTheContractTest()
    {
        var random = new Random(SEED);
        var challenge = ProofLangSanitizer.Challenge(CHALLENGES[0]).Value!;
        var seeds = CHALLENGES.Select(text => (Kind: ProofLangCaseKind.Challenge, Pieces: ProofLangMutations.Pieces(text)))
            .Concat(SOLUTIONS.Select(text => (Kind: ProofLangCaseKind.Solution, Pieces: ProofLangMutations.Pieces(text))))
            .Concat(MODULES.Select(text => (Kind: ProofLangCaseKind.Module, Pieces: ProofLangMutations.Pieces(text))))
            .ToArray();
        var codes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var accepted = new Dictionary<ProofLangCaseKind, int> { [ProofLangCaseKind.Challenge] = 0, [ProofLangCaseKind.Solution] = 0, [ProofLangCaseKind.Module] = 0 };
        var watch = Stopwatch.StartNew();

        for (var round = 0; round < ROUNDS; round++)
        {
            var (kind, seed) = seeds[random.Next(seeds.Length)];
            var pieces = new List<string>(seed);
            for (var changes = random.Next(MOST_CHANGES + 1); changes > 0; changes--)
                ProofLangMutations.Apply(pieces, random.Next(ProofLangMutations.KINDS), random);

            var text = string.Concat(pieces);
            var refusal = Check(kind, text, challenge);
            var again = Check(kind, new string(text.AsSpan()), challenge);

            ProofLangRuns.Hold(ProofLangLexer.Read(text));
            ProofLangRuns.Hold(refusal, text);
            if (refusal == null ? again != null : again == null || !refusal.Is(again))
                Assert.Fail($"round {round}: the same text gave two outcomes: {refusal} / {again}\n{ProofLangRuns.Shown(text)}");

            if (refusal == null)
                accepted[kind]++;
            else
                codes[refusal.Code] = codes.GetValueOrDefault(refusal.Code) + 1;
        }

        watch.Stop();
        var all = accepted.Values.Sum();
        TestContext.Out.WriteLine($"{ROUNDS} rounds in {watch.ElapsedMilliseconds} ms: {all} accepted ({string.Join(", ", accepted.Select(pair => $"{pair.Value} as a {pair.Key}"))}), {ROUNDS - all} refused");
        foreach (var (code, count) in codes)
            TestContext.Out.WriteLine($"  {code}: {count}");

        // The fuzz is worth its name only while it reaches both outcomes, and every rule.
        Assert.Multiple(() =>
        {
            Assert.That(accepted.Values, Is.All.GreaterThan(ROUNDS / 100), "texts of every kind are accepted");
            Assert.That(ROUNDS - all, Is.GreaterThan(ROUNDS / 3));
            Assert.That(codes.Keys, Is.EquivalentTo(ProofRefusalCodes.All), "every code is reached");
            Assert.That(codes.Values, Is.All.GreaterThan(20), "and none by a fluke");
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)), "the fuzz runs everywhere, every time");
        });
    }

    #endregion

    #region Tools

    /// <summary>Checks a text, holds an accepted one to what the sanitizer promises of it, and gives the refusal.</summary>
    private static ProofRefusalData? Check(ProofLangCaseKind kind, string text, ProofLangChallenge challenge)
    {
        switch (kind)
        {
            case ProofLangCaseKind.Challenge:
                var asChallenge = ProofLangSanitizer.Challenge(text, LIMITS);
                if (asChallenge.IsAccepted)
                    HoldChallenge(asChallenge.Value, text);

                return asChallenge.Refusal;

            case ProofLangCaseKind.Solution:
                var asSolution = ProofLangSanitizer.Solution(challenge, text, LIMITS);
                if (asSolution.IsAccepted)
                    HoldSolution(asSolution.Value, text);

                return asSolution.Refusal;

            default:
                var asModule = ProofLangSanitizer.Module(text, ProofLangRuns.IMPORTS, LIMITS);
                if (asModule.IsAccepted)
                    HoldModule(asModule.Value, text);

                return asModule.Refusal;
        }
    }

    private static void HoldChallenge(ProofLangChallenge challenge, string text)
    {
        var code = Visible(text);
        if (REFUSED_WORD.Match(code) is { Success: true } word)
            Assert.Fail($"an accepted challenge holds the refused word {word.Value}: {ProofLangRuns.Shown(text)}");

        if (COMMAND_WORD.Matches(code).Count != 1 || !ProofLangSanitizer.Name(challenge.Name).IsAccepted || !text.AsSpan(0, challenge.HeadLength).EndsWith(":="))
            Assert.Fail($"an accepted challenge is not one theorem of a plain name with its head: {ProofLangRuns.Shown(text)}");

        // What is accepted as a challenge can carry a body.
        var body = ProofLangSanitizer.Solution(challenge, "by simp");
        var assembly = ProofLangAssembler.Assemble(new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = 1 }, body.Value!);
        if (assembly.Challenge.Lines != text.AsSpan().Count('\n') + (text.EndsWith('\n') ? 0 : 1))
            Assert.Fail($"the lines of an assembled challenge are not its lines: {ProofLangRuns.Shown(text)}");
    }

    private static void HoldSolution(ProofLangSolution solution, string text)
    {
        var code = Visible(text);
        if (REFUSED_WORD.Match(code) is { Success: true } word)
            Assert.Fail($"an accepted solution holds the refused word {word.Value}: {ProofLangRuns.Shown(text)}");

        var commands = COMMAND_WORD.Matches(code).Count;
        var split = ProofLangSplitter.Split(ProofLangLexer.Read(text)).Count;
        if (commands != (solution.IsDeclaration ? 1 : 0) || split != commands)
            Assert.Fail($"an accepted solution ({(solution.IsDeclaration ? "a declaration" : "a body")}) holds {commands} command keyword(s), {split} by the splitter: {ProofLangRuns.Shown(text)}");

        var assembly = ProofLangAssembler.Assemble(new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = 1 }, solution);
        if (assembly.Head.IsEmpty != solution.IsDeclaration || assembly.Report.Last != assembly.Text.AsSpan().Count('\n'))
            Assert.Fail($"an accepted solution is not assembled as what it is: {ProofLangRuns.Shown(text)}");
    }

    private static void HoldModule(ProofLangModule module, string text)
    {
        // A module holds `import`, `notation` and `notation3` as commands of their own: the module's rules hold them.
        var visible = Visible(text).Replace("import", "      ").Replace("notation3", "         ").Replace("notation", "        ");
        if (REFUSED_WORD.Match(visible) is { Success: true } word)
            Assert.Fail($"an accepted module holds the refused word {word.Value}: {ProofLangRuns.Shown(text)}");

        if (module.DefinesNotation != Regex.IsMatch(Visible(text), @"(?<![\w'!?.])notation3?(?![\w'!?])"))
            Assert.Fail($"an accepted module says it defines notation ({module.DefinesNotation}) by another reading than its words: {ProofLangRuns.Shown(text)}");

        if (module.Imports.Except(ProofLangRuns.IMPORTS).Any() || module.Theorems.Any(name => name.Length == 0))
            Assert.Fail($"an accepted module imports {string.Join(", ", module.Imports)} and declares {string.Join(", ", module.Theorems)}: {ProofLangRuns.Shown(text)}");
    }

    /// <summary>
    /// A text as Lean's reading of words sees it: a blank for every character of a comment, a
    /// string, a character literal and a name behind a backtick, and a letter for every character
    /// of a part of a name between guillemets, so that the name around it stays one name.
    /// </summary>
    private static string Visible(string text)
    {
        var read = ProofLangLexer.Read(text);
        var visible = text.ToCharArray();
        foreach (var token in read.Tokens)
        {
            if (token.IsText)
                Array.Fill(visible, ' ', token.Offset, token.Length);
        }

        return GUILLEMETS.Replace(new string(visible), match => new string('a', match.Length));
    }

    #endregion
}
