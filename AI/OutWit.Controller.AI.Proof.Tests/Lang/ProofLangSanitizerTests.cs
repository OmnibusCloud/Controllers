using System.Text;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// What the sanitizer gives for a text it accepts (the facts a caller builds on), and what holds
/// of every refusal: it is the first in the order of the text, the same on every run, and shows
/// no more of the text than one token.
/// </summary>
[TestFixture]
public sealed class ProofLangSanitizerTests
{
    #region Fact Tests

    [Test]
    public void AnAcceptedChallengeGivesItsNameAndItsHeadTest()
    {
        var plain = ProofLangRuns.Challenge().Value!;
        var term = ProofLangRuns.Challenge("/-- a := b -/\ntheorem A.\u00abb\u00bb (x : Nat := 1) : x = x :=\n  sorry -- := sorry").Value!;

        Assert.Multiple(() =>
        {
            Assert.That(plain.Name, Is.EqualTo("foo"));
            Assert.That(plain.Text, Is.EqualTo(ProofLangRuns.CHALLENGE));
            Assert.That(plain.Text[..plain.HeadLength], Is.EqualTo("theorem foo (n : Nat) : n + 0 = n :="));
            Assert.That(term.Name, Is.EqualTo("A.b"), "a plain part between guillemets is the part");
            Assert.That(term.Text[..term.HeadLength], Is.EqualTo("/-- a := b -/\ntheorem A.\u00abb\u00bb (x : Nat := 1) : x = x :="), "the first sign outside every bracket and every comment, the documentation comment before it included");
        });
    }

    [Test]
    public void AnAcceptedSolutionSaysWhetherItIsABodyOrADeclarationTest()
    {
        var body = ProofLangRuns.Solution("by simp").Value!;
        var declaration = ProofLangRuns.Solution(ProofLangRuns.DECLARATION).Value!;
        var documented = ProofLangRuns.Solution("/-- a -/ lemma foo : True := trivial").Value!;
        var named = ProofLangRuns.Solution("theorem_of_mine n").Value!;

        Assert.Multiple(() =>
        {
            Assert.That(body.IsDeclaration, Is.False);
            Assert.That(declaration.IsDeclaration, Is.True);
            Assert.That(documented.IsDeclaration, Is.True);
            Assert.That(named.IsDeclaration, Is.False, "the first token decides, whole: a name that starts like the keyword is a body");
            Assert.That(body.Challenge.Name, Is.EqualTo("foo"));
            Assert.That(declaration.Text, Is.EqualTo(ProofLangRuns.DECLARATION));
        });
    }

    [Test]
    public void AnAcceptedModuleGivesItsImportsAndTheFullNamesOfItsTheoremsTest()
    {
        var module = ProofLangRuns.Module(string.Join('\n',
            "import Mathlib.Data.Real.Basic",
            "import Statements",
            "theorem top : True := sorry",
            "namespace A",
            "theorem b : True := sorry",
            "namespace B.C",
            "section S",
            "theorem d.e : True := by sorry",
            "theorem _root_.f : True := sorry",
            "theorem \u00abg h\u00bb : True := sorry",
            "end S",
            "def notATheorem : Nat := 0",
            "end B.C",
            "theorem i : True := sorry",
            "end A",
            "theorem j : True := sorry")).Value!;

        Assert.Multiple(() =>
        {
            Assert.That(module.Imports, Is.EqualTo(new[] { "Mathlib.Data.Real.Basic", "Statements" }));
            Assert.That(module.Theorems, Is.EqualTo(new[] { "top", "A.b", "A.B.C.d.e", "f", "A.B.C.\u00abg h\u00bb", "A.i", "j" }));
        });
    }

    [Test]
    public void AModuleMayImportOnlyWhatItsCallerAllowsTest()
    {
        const string text = "import Statements\ntheorem a : True := sorry";

        Assert.Multiple(() =>
        {
            Assert.That(ProofLangSanitizer.Module(text, ["Statements"]).IsAccepted, Is.True);
            Assert.That(ProofLangSanitizer.Module(text, []).Refusal!.Code, Is.EqualTo(ProofRefusalCodes.COMMAND_NOT_ALLOWED));
            Assert.That(ProofLangSanitizer.Module(text, ["statements", "Statements.More", "Mathlib"]).Refusal!.Construct, Is.EqualTo("Statements"), "by its full name, exactly");
            Assert.That(ProofLangSanitizer.Module("import \u00abStatements\u00bb", ["Statements"]).IsAccepted, Is.True, "a part between guillemets is the part");
        });
    }

    [Test]
    public void ANameOfAScopeIsTakenOnlyWhereLeanTakesItTest()
    {
        // A name at the start of the next line is no part of an end or a section: Lean asks for it further right.
        var closed = ProofLangRuns.Module("section\ntheorem a : True := sorry\nend\n  -- done");
        var named = ProofLangRuns.Module("namespace A\ntheorem a : True := sorry\n  end\n    A");
        var apart = ProofLangRuns.Module("namespace A\ntheorem a : True := sorry\nend\nA");

        Assert.Multiple(() =>
        {
            Assert.That(closed.IsAccepted, Is.True);
            Assert.That(named.IsAccepted, Is.True, "further right than the command starts: the command's name");
            ProofLangRuns.Refused(apart.Refusal, ProofRefusalCodes.SYNTAX_ERROR, 3, "end");
        });
    }

    #endregion

    #region Refusal Tests

    [Test]
    public void TheFirstRefusalInTheOrderOfTheTextIsTheOneReportedTest()
    {
        Assert.Multiple(() =>
        {
            // A refused word before a string that is left open, and the other way round.
            ProofLangRuns.Refused(ProofLangRuns.Solution(ProofLangRuns.DECLARATION + "\nrun_cmd x\n\"open").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "run_cmd");
            ProofLangRuns.Refused(ProofLangRuns.Solution(ProofLangRuns.DECLARATION + "\n\"open\nrun_cmd x").Refusal, ProofRefusalCodes.SYNTAX_ERROR, 2, "\"open run_cmd x");

            // A second declaration before a refused word, and the other way round.
            ProofLangRuns.Refused(ProofLangRuns.Solution(ProofLangRuns.DECLARATION + "\ndef a := 1\nrun_cmd x").Refusal, ProofRefusalCodes.DECLARATION_COUNT, 2, "def");
            ProofLangRuns.Refused(ProofLangRuns.Solution(ProofLangRuns.DECLARATION + "\nrun_cmd x\ndef a := 1").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "run_cmd");

            // Another name before a refused option; a refused option before a shape that the end of the text would break.
            ProofLangRuns.Refused(ProofLangRuns.Solution("theorem bar : True := by\n  set_option maxHeartbeats 0 in simp").Refusal, ProofRefusalCodes.NAME_MISMATCH, 1, "bar");
            ProofLangRuns.Refused(ProofLangRuns.Challenge("theorem foo : (set_option maxHeartbeats 0 in True) := trivial").Refusal, ProofRefusalCodes.OPTION_NOT_ALLOWED, 1, "maxHeartbeats");

            // What the end of a text breaks is not said of a text that could not be read to its end.
            ProofLangRuns.Refused(ProofLangRuns.Challenge("theorem foo : True := by simp \"open").Refusal, ProofRefusalCodes.SYNTAX_ERROR, 1, "\"open");

            // A character a text may not hold is found before anything is read, wherever it stands.
            ProofLangRuns.Refused(ProofLangRuns.Solution("run_cmd x\n\"open\n\tsimp").Refusal, ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 3, "U+0009");
        });
    }

    [Test]
    public void ARefusalShowsOneTokenCutToSixtyFourCharactersAndNoMoreOfTheTextTest()
    {
        const string marker = "zzqqxxjj";
        var name = new string('k', 100);
        var texts = new[]
        {
            $"theorem {name} : {marker} := by simp",
            $"{ProofLangRuns.DECLARATION}\n\"{marker} {name}",
            $"{ProofLangRuns.DECLARATION}\n/- {name} {marker}",
            $"{ProofLangRuns.DECLARATION}\n#eval{name} {marker}",
            $"{ProofLangRuns.DECLARATION} {marker}\nrun_cmd {name}",
            $"{ProofLangRuns.DECLARATION}\ntheorem {name} : {marker} := trivial"
        };

        Assert.Multiple(() =>
        {
            foreach (var text in texts)
            {
                var refusal = ProofLangRuns.Solution(text).Refusal;
                Assert.That(refusal, Is.Not.Null, text);
                Assert.That(refusal!.Reason, Does.Not.Contain(marker).And.Not.Contain("kkk"), "the reason holds nothing of the text");
                Assert.That(refusal.Construct.Length, Is.LessThanOrEqualTo(ProofLangRuns.CONSTRUCT_CHARACTERS));
            }

            Assert.That(ProofLangRuns.Solution(texts[0]).Refusal!.Construct, Is.EqualTo(new string('k', 61) + "..."), "a long token is cut");
            Assert.That(ProofLangRuns.Solution(ProofLangRuns.DECLARATION + "\n\"a\nb\u03b1c").Refusal!.Construct, Is.EqualTo("\"a b\u03b1c"), "a line end is shown as a blank");
        });
    }

    [Test]
    public void TheSameTextGivesTheSameRefusalMemberForMemberTest()
    {
        foreach (var item in ProofLangCorpus.Written().Where(item => item.Kind == ProofLangCaseKind.Solution))
        {
            var first = ProofLangRuns.Solution(item.Text).Refusal;
            var second = ProofLangRuns.Solution(new string(item.Text.AsSpan())).Refusal;
            var bytes = ProofLangSanitizer.Solution(ProofLangRuns.Challenge().Value!, EncodeOrEmpty(item.Text)).Refusal;

            if (first == null ? second != null : second == null || !first.Is(second))
                Assert.Fail($"{item}: two runs gave {first} and {second}");

            if (IsText(item.Text) && (first == null ? bytes != null : bytes == null || !first.Is(bytes)))
                Assert.Fail($"{item}: the text as bytes gave {bytes}, as a string {first}");
        }
    }

    [Test]
    public void BytesThatAreNoTextAreRefusedWithTheLineOfTheFirstSuchByteTest()
    {
        var challenge = ProofLangRuns.Challenge().Value!;
        var text = Encoding.UTF8.GetBytes("by\n  simp\n  ");
        byte[][] broken = [[0xFF], [0xC3], [0xE2, 0x82], [0xC0, 0xAF], [0xED, 0xA0, 0x80], [0xF8, 0x88, 0x80, 0x80, 0x80]];

        Assert.Multiple(() =>
        {
            foreach (var bytes in broken)
            {
                byte[] inside = [.. text, .. bytes, (byte)'\n', (byte)'x'];
                ProofLangRuns.Refused(ProofLangSanitizer.Solution(challenge, inside).Refusal, ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 3, "");
                Assert.That(ProofLangSanitizer.Challenge(bytes).Refusal!.Line, Is.EqualTo(1));
                Assert.That(ProofLangSanitizer.Module(bytes, []).Refusal!.Code, Is.EqualTo(ProofRefusalCodes.CHARACTER_NOT_ALLOWED));
            }

            byte[] marked = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(ProofLangRuns.CHALLENGE)];
            Assert.That(ProofLangSanitizer.Solution(challenge, Encoding.UTF8.GetBytes("by simp -- \u03b1 \ud83d\ude00")).IsAccepted, Is.True);
            Assert.That(ProofLangSanitizer.Challenge(Encoding.UTF8.GetBytes(ProofLangRuns.CHALLENGE)).Value!.Name, Is.EqualTo("foo"));
            ProofLangRuns.Refused(ProofLangSanitizer.Challenge(marked).Refusal, ProofRefusalCodes.CHARACTER_NOT_ALLOWED, 1, "U+FEFF");
        });
    }

    [Test]
    public void ACallersOwnMistakeIsAnExceptionAndNoRefusalTest()
    {
        var challenge = ProofLangRuns.Challenge().Value!;

        Assert.Multiple(() =>
        {
            Assert.That(() => ProofLangSanitizer.Challenge((string)null!), Throws.ArgumentNullException);
            Assert.That(() => ProofLangSanitizer.Solution(null!, "by simp"), Throws.ArgumentNullException);
            Assert.That(() => ProofLangSanitizer.Solution(challenge, (string)null!), Throws.ArgumentNullException);
            Assert.That(() => ProofLangSanitizer.Module("", null!), Throws.ArgumentNullException);
            Assert.That(() => ProofLangSanitizer.Name(null!), Throws.ArgumentNullException);
            Assert.That(() => ProofLangSanitizer.Open(null!), Throws.ArgumentNullException);
        });
    }

    #endregion

    #region Tools

    private static bool IsText(string text)
    {
        return !text.Any(char.IsSurrogate) || text.EnumerateRunes().All(rune => rune.Value != 0xFFFD);
    }

    private static byte[] EncodeOrEmpty(string text)
    {
        return IsText(text) ? Encoding.UTF8.GetBytes(text) : [];
    }

    #endregion
}
