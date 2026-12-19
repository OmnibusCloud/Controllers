using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The keywords of commands that the token table of the profile's environment holds and a
/// reading of Mathlib's sources did not meet: macros of Lean's own library that declare theorems,
/// instances, simplification procedures, evaluators or the elaborator of a quotation in bulk, and
/// Mathlib's old spellings of three commands. Each starts a command wherever it stands outside a
/// comment and a string, so a text of an item is refused for it wherever a command may stand; as
/// text it passes.
/// <para>
/// The list is written out here and not taken from the package, so that a keyword dropped from
/// the package's table fails its cases.
/// </para>
/// </summary>
[TestFixture]
public sealed class ProofLangCommandKeywordTests
{
    #region Constants

    /// <summary>The keywords, as the token table of the profile holds them.</summary>
    private static readonly string[] KEYWORDS =
    [
        "declare_bitwise_int_theorems", "declare_bitwise_uint_theorems", "declare_decidable_int_quantifiers", "declare_decidable_uint_quantifiers",
        "declare_eval_bin", "declare_eval_bin_bitwise", "declare_eval_bin_bool_pred", "declare_int_theorems", "declare_sint_simprocs", "declare_uint_simprocs",
        "declare_uint_theorems", "elab_stx_quot", "deprecate", "variables", "whatsnew"
    ];

    #endregion

    #region Command Tests

    [Test]
    public void EveryKeywordStartsACommandWhereverItStandsTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var keyword in KEYWORDS)
            {
                Assert.That(ProofLangWords.COMMANDS, Does.Contain(keyword), "a keyword of the layer's table");
                Assert.That(Heads($"theorem a : True := trivial\n{keyword} UInt8 8"), Is.EqualTo($"theorem {keyword}"), $"{keyword} at the start of a line");
                Assert.That(Heads($"theorem a : f (x\n  [y, {keyword} z"), Is.EqualTo($"theorem {keyword}"), $"{keyword} behind unclosed brackets");
            }
        });
    }

    [Test]
    public void EveryKeywordIsRefusedWhereverACommandMayStandTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var keyword in KEYWORDS)
            {
                ProofLangRuns.Refused(ProofLangRuns.Solution($"by\n  simp\n{keyword} UInt8 8").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 3, keyword);
                ProofLangRuns.Refused(ProofLangRuns.Solution($"by\n  exact f (a\n    {keyword} x").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 3, keyword);
                ProofLangRuns.Refused(ProofLangRuns.Solution($"{ProofLangRuns.DECLARATION}\n{keyword} x").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, keyword);
                ProofLangRuns.Refused(ProofLangRuns.Challenge($"{ProofLangRuns.CHALLENGE}\n{keyword} x").Refusal, ProofRefusalCodes.CHALLENGE_INVALID, 2, keyword);
                ProofLangRuns.Refused(ProofLangRuns.Module($"theorem a : True := sorry\n{keyword} x").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, keyword);
            }

            // The old spellings that wrap a command: refused for the wrapper, not taken for a second declaration.
            ProofLangRuns.Refused(ProofLangRuns.Solution($"whatsnew in\n{ProofLangRuns.DECLARATION}").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "whatsnew");
            ProofLangRuns.Refused(ProofLangRuns.Solution($"deprecate to foo \"2026-01-01\"\n{ProofLangRuns.DECLARATION}").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "deprecate");
            ProofLangRuns.Refused(ProofLangRuns.Module("variables (n : Nat)\ntheorem a : n = n := sorry").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "variables");
        });
    }

    [Test]
    public void EveryKeywordAsTextPassesTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var keyword in KEYWORDS)
            {
                foreach (var text in new[]
                         {
                             $"by simp -- {keyword} x", $"by\n  /- {keyword} x -/\n  simp", $"by exact f \"{keyword} x\"", $"by exact f \u00ab{keyword}\u00bb",
                             $"by exact Foo.{keyword} x", $"by exact {keyword}_of x", $"by exact f `{keyword}"
                         })
                {
                    var solution = ProofLangRuns.Solution(text);
                    Assert.That(solution.IsAccepted, Is.True, $"{ProofLangRuns.Shown(text)}: {solution.Refusal?.Reason}");
                }
            }

            Assert.That(ProofLangRuns.Module("variable (n : Nat)\ntheorem a : n = n := sorry").IsAccepted, Is.True, "the spelling of Lean's own command passes in a module");
        });
    }

    #endregion

    #region Tools

    private static string Heads(string text)
    {
        var read = ProofLangRuns.Read(text);
        return string.Join(' ', ProofLangSplitter.Split(read).Select(command => read.Span(read.CodeToken(command.Head)).ToString()));
    }

    #endregion
}
