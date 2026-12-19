using System.Text;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The readings the tests of the real sources count with, held on small texts: which hash atoms
/// a source declares as syntax, which files reach outside, the hash signs at the start of a
/// line that start no command, and the options proofs set. The real sources are read only on
/// the build server; what they count rests on these readings.
/// </summary>
[TestFixture]
public sealed class ProofLangCensusTests
{
    #region Library Tests

    [Test]
    public void AnAtomIsDeclaredOnlyInACommandThatDeclaresSyntaxTest()
    {
        var stats = new ProofLangLibraryStats();
        stats.Add("lean", "Parser.lean", Bytes("@[builtin_command_parser] def eval := leading_parser \"#eval \" >> termParser\n"));
        stats.Add("pkg", "Cmd.lean", Bytes("/-- `#help \"#e\"` -/\nsyntax (name := helpCmd) \"#help \" ident : command\nelab \"#find \" t:term : command => pure ()\n"));
        stats.Add("pkg", "Linter.lean", Bytes("def names : List String := [\"#adaptation_note\", \"#d62728\"]\n#help command \"#e\"\nnotation \"#[\" x \"]\" => f x\n"));
        stats.Add("mathlib", "Broken.lean", Bytes("syntax \"#ok \" : command\ndef x := \"open"));

        Assert.Multiple(() =>
        {
            Assert.That(stats.Declared.Keys, Is.EquivalentTo(new[] { "#eval", "#help", "#find", "#ok" }));
            Assert.That(stats.DeclaredBy["#eval"], Is.EquivalentTo(new[] { "lean" }));
            Assert.That(stats.DeclaredBy["#find"], Is.EquivalentTo(new[] { "pkg" }));
            Assert.That(stats.DeclaredOther.Keys, Is.EquivalentTo(new[] { "#[" }), "a hash sign and no word");
            Assert.That(stats.Mentioned.Keys, Is.EquivalentTo(new[] { "#adaptation_note", "#d62728", "#e" }), "strings outside a declaration of syntax; a comment is no string");
            Assert.That(stats.Faults, Has.Count.EqualTo(1).And.Some.StartsWith("mathlib:Broken.lean:2:"));
            Assert.That(stats.Files, Is.EqualTo(4));
        });
    }

    [Test]
    public void AFileThatReachesOutsideIsCountedByWhatItReachesTest()
    {
        var stats = new ProofLangLibraryStats();
        stats.Add("pkg", "A.lean", Bytes("def run : IO Unit := do\n  let _ \u2190 IO.Process.output { cmd := \"curl\" }\n"));
        stats.Add("pkg", "B.lean", Bytes("def read : IO String := IO.FS.readFile \"x\"\ndef js := include_str \"a.js\"\n"));
        stats.Add("pkg", "C.lean", Bytes("def env : IO Unit := do let _ \u2190 IO.getEnv \"CI\"\n-- MyIO.Processor, curly\n"));

        Assert.Multiple(() =>
        {
            Assert.That(stats.Reaches.Keys, Is.EquivalentTo(new[] { "process", "network", "file read", "environment" }));
            Assert.That(stats.Reaches["process"], Is.EquivalentTo(new Dictionary<string, int> { ["pkg:A.lean"] = 1 }));
            Assert.That(stats.Reaches["network"].Keys, Is.EquivalentTo(new[] { "pkg:A.lean" }));
            Assert.That(stats.Reaches["file read"], Is.EquivalentTo(new Dictionary<string, int> { ["pkg:B.lean"] = 2 }));
            Assert.That(stats.Reaches["environment"].Keys, Is.EquivalentTo(new[] { "pkg:C.lean" }));
        });
    }

    [Test]
    public void ADeclarationOfSyntaxThatNamesAReaderIsFoundWithItsNamespaceTest()
    {
        var stats = new ProofLangLibraryStats();
        stats.Add("pkg", "Reader.lean", Bytes("def textFn : ParserFn := takeWhile1Fn (fun c => c != '<') \"text\"\ndef plain : Parser := ident\n"));
        stats.Add("pkg", "Use.lean", Bytes(
            "namespace A.B\nscoped syntax textFn : term\nsection\nlocal notation \"<<\" x \">>\" => textFn x\nsyntax plain : term\nend\nend A.B\n"
            + "namespace C\nsyntax textFn \"!\" : term\nscoped syntax \"x\" rawCh : term\nend C\n"
            + "@[scoped term_parser] def own := leading_parser rawFn\n"));

        Assert.Multiple(() =>
        {
            Assert.That(stats.Readers.Readers.Keys, Is.EquivalentTo(new[] { "textFn", "own" }), "the definitions that call a primitive that reads characters");
            Assert.That(stats.Readers.Declarations(), Is.EqualTo(new[]
            {
                ("A.B", true, "pkg:Use.lean:2", "textFn"),
                ("C", false, "pkg:Use.lean:9", "textFn"),
                ("C", true, "pkg:Use.lean:10", "rawCh"),
                ("", true, "pkg:Use.lean:12", "own,rawFn")
            }), "a reader named behind a notation's arrow, and syntax that names none, are no uses");
        });
    }

    #endregion

    #region Source Tests

    [Test]
    public void AHashSignAtTheStartOfALineThatStartsNoCommandIsCountedTest()
    {
        var stats = new ProofLangSourceStats();
        stats.Add("A.lean", Bytes("theorem a : #s = 1 := by\n  simp\n#S\n#eval 1\n# x\n#\u03b1 = 1\n  #t\n"));

        Assert.Multiple(() =>
        {
            Assert.That(stats.HashSignsAtLineStart, Is.EquivalentTo(new Dictionary<string, long> { ["#S"] = 1, ["#\u03b1"] = 1 }));
            Assert.That(stats.HashWords, Is.EquivalentTo(new Dictionary<string, long> { ["#eval"] = 1 }));
        });
    }

    [Test]
    public void TheOptionsOfAPrefixAreCountedByTheCommandTheyStandInTest()
    {
        var stats = new ProofLangSourceStats();
        stats.Add("A.lean", Bytes(
            "set_option linter.unusedVariables false in\ntheorem a : True := by\n  set_option maxRecDepth 100 in simp\n"
            + "set_option pp.all true in\n#check a\nset_option autoImplicit false\n"
            + "lemma b : True := by\n  set_option backward.isDefEq.respectTransparency false in\n  exact (set_option 5 in trivial)\n"));

        Assert.Multiple(() =>
        {
            Assert.That(stats.OptionsInDeclarations, Is.EquivalentTo(new Dictionary<string, long>
            {
                ["linter.unusedVariables"] = 1, ["maxRecDepth"] = 1, ["backward.isDefEq.respectTransparency"] = 1
            }));
            Assert.That(stats.OptionsElsewhere, Is.EquivalentTo(new Dictionary<string, long> { ["pp.all"] = 1 }), "a set_option that is a command sets for no proof");
        });
    }

    #endregion

    #region Tools

    private static byte[] Bytes(string text)
    {
        return Encoding.UTF8.GetBytes(text);
    }

    #endregion
}
