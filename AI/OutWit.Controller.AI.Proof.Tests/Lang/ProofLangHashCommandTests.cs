using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The table of the commands of a hash sign, and the reading of a hash sign by it: a text is
/// refused where an entry of the table starts, glued to more letters or not, and a hash sign
/// that starts none is a symbol, as it is to Lean's reader of tokens.
/// </summary>
[TestFixture]
public sealed class ProofLangHashCommandTests
{
    #region Constants

    /// <summary>The entries of the table: 29 of Lean, 36 of the libraries Mathlib rests on, 48 of Mathlib, 2 of the controller.</summary>
    private const int ENTRIES = 115;

    private static readonly Regex ENTRY = new("^#[A-Za-z_][A-Za-z0-9_'!?]*$", RegexOptions.CultureInvariant);

    #endregion

    #region Table Tests

    [Test]
    public void TheTableHoldsEveryEntryOnceAndEachIsAWordBehindAHashSignTest()
    {
        var all = ProofLangHashCommands.OF_LEAN.Concat(ProofLangHashCommands.OF_LIBRARIES).Concat(ProofLangHashCommands.OF_MATHLIB).Concat(ProofLangHashCommands.OWN).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(all, Is.Unique, "no entry in two of the lists");
            Assert.That(ProofLangHashCommands.ALL, Is.EquivalentTo(all));
            Assert.That(ProofLangHashCommands.ALL, Has.Count.EqualTo(ENTRIES));
            Assert.That(ProofLangHashCommands.OWN, Is.EquivalentTo(new[] { ProofLangPrelude.MEASURE, ProofLangPrelude.REPORT }));
            foreach (var entry in all)
            {
                Assert.That(ENTRY.IsMatch(entry), Is.True, $"{entry} is a hash sign and a word");
                Assert.That(entry.Skip(1).All(ProofLangHashCommands.IsOfAnEntry), Is.True, $"{entry} is made of the characters the reading looks at");
            }

            foreach (var list in new[] { ProofLangHashCommands.OF_LEAN, ProofLangHashCommands.OF_LIBRARIES, ProofLangHashCommands.OF_MATHLIB })
                Assert.That(list, Is.Ordered.Using((IComparer<string>)StringComparer.Ordinal), "each list in the order of its bytes: an entry is found where a reader looks for it");
        });
    }

    [Test]
    public void TheLongestEntryATextStartsWithIsTheOneMatchedTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var entry in ProofLangHashCommands.ALL)
            {
                Assert.That(ProofLangHashCommands.Match(entry), Is.EqualTo(entry.Length), entry);
                Assert.That(ProofLangHashCommands.Match(entry + ProofLangCorpusHashWords.GLUED), Is.EqualTo(entry.Length), $"{entry} glued to more letters");
                Assert.That(ProofLangHashCommands.Match(entry + " x"), Is.EqualTo(entry.Length));
                Assert.That(ProofLangHashCommands.Match(entry + "."), Is.EqualTo(entry.Length));
            }

            Assert.That(ProofLangHashCommands.Match("#check_tactic_failure"), Is.EqualTo("#check_tactic_failure".Length));
            Assert.That(ProofLangHashCommands.Match("#check_tactic_failur"), Is.EqualTo("#check_tactic".Length));
            Assert.That(ProofLangHashCommands.Match("#check_tacti"), Is.EqualTo("#check".Length));
            Assert.That(ProofLangHashCommands.Match("#chec"), Is.Zero);
            Assert.That(ProofLangHashCommands.Match("#"), Is.Zero);
            Assert.That(ProofLangHashCommands.Match("#s"), Is.Zero);
            Assert.That(ProofLangHashCommands.Match("#Eval"), Is.Zero, "by its spelling, letter for letter");
            Assert.That(ProofLangHashCommands.Match("# eval"), Is.Zero);
            Assert.That(ProofLangHashCommands.Match("#" + new string('a', 100_000)), Is.Zero, "a long word costs no more than the longest entry");
        });
    }

    #endregion

    #region Text Tests

    [Test]
    public void AnEntryIsRefusedInEveryKindOfTextTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var entry in ProofLangHashCommands.ALL)
            {
                ProofLangRuns.Refused(ProofLangRuns.Challenge($"theorem foo : ({entry} x) = 1 := sorry").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, entry);
                ProofLangRuns.Refused(ProofLangRuns.Solution($"by\n  {entry}{ProofLangCorpusHashWords.GLUED}").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, entry);
                ProofLangRuns.Refused(ProofLangRuns.Module($"theorem a : True := sorry\n{entry} a").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, entry);
            }
        });
    }

    [Test]
    public void TheNumberOfElementsOfAFiniteSetIsNoCommandTest()
    {
        const string statement = "theorem foo (s t : Finset \u2115) (\u03b1 : Type) [Fintype \u03b1] : #s + #t + #(s \u2229 t) + #\u03b1 = #[1, 2].size";
        var challenge = ProofLangRuns.Challenge(statement + " := by sorry");

        Assert.Multiple(() =>
        {
            Assert.That(challenge.IsAccepted, Is.True, challenge.Refusal?.Reason);
            Assert.That(ProofLangSanitizer.Solution(challenge.Value!, "by\n  have h : #s \u2264 #S := by simp\n  omega").IsAccepted, Is.True);
            Assert.That(ProofLangSanitizer.Solution(challenge.Value!, statement + " := by\n  rw [show #s = #t from rfl]").IsAccepted, Is.True);
            Assert.That(ProofLangRuns.Module(statement + " := sorry").IsAccepted, Is.True);
            Assert.That(ProofLangSplitter.Split(ProofLangRuns.Read("theorem a : #s = 1 := by\n  simp\n#S\n#print a")), Has.Count.EqualTo(2), "a hash sign before a name starts no command, at the start of a line or elsewhere");
        });
    }

    #endregion
}
