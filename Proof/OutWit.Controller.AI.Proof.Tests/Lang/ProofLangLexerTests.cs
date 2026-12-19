using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The lexer on comments, names, numbers and symbols: what Lean skips, where a word begins and
/// ends, and what Lean's own reader of tokens refuses. Every reading here is also held to the
/// rule of all readings: the tokens, in order, are the text.
/// </summary>
[TestFixture]
public sealed class ProofLangLexerTests
{
    #region Comment Tests

    [Test]
    public void ALineCommentEndsWithItsLineTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("a -- run_cmd x\nb"), Is.EqualTo("Name(a) Name(b)"));
            Assert.That(ProofLangRuns.Code("a --"), Is.EqualTo("Name(a)"));
            Assert.That(ProofLangRuns.Code("a - - b"), Is.EqualTo("Name(a) Symbol(-) Symbol(-) Name(b)"), "two dashes apart are two symbols");
            Assert.That(ProofLangRuns.Read("a -- b\r\nc").Tokens.Select(token => token.Kind), Is.EqualTo(new[]
            {
                ProofLangTokenKind.Name, ProofLangTokenKind.Blank, ProofLangTokenKind.LineComment, ProofLangTokenKind.Blank, ProofLangTokenKind.Name
            }));
        });
    }

    [Test]
    public void ABlockCommentNestsAndEndsWhereItsOpeningsAreClosedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("a /- x -/ b"), Is.EqualTo("Name(a) Name(b)"));
            Assert.That(ProofLangRuns.Code("a /- x /- y -/ z -/ b"), Is.EqualTo("Name(a) Name(b)"));
            Assert.That(ProofLangRuns.Code("a /- x -/ b -/ c"), Is.EqualTo("Name(a) Name(b) Symbol(-) Symbol(/) Name(c)"), "a closer alone is two symbols");
            Assert.That(ProofLangRuns.Code("a /- x --/ b"), Is.EqualTo("Name(a) Name(b)"), "two dashes before the closer start no line comment inside a block comment");
            Assert.That(ProofLangRuns.Code("a /- \" -/ b /- \" -/ c"), Is.EqualTo("Name(a) Name(b) Name(c)"), "a quote in a comment opens no string");
            Assert.That(ProofLangRuns.Code("a /- x -/-- y\nb"), Is.EqualTo("Name(a) Name(b)"), "a line comment directly behind a closer");
        });
    }

    [Test]
    public void TheCharacterBehindAnOpeningIsNeverPartOfAClosingTest()
    {
        // Lean looks at the third character only to tell a documentation comment; it is never the
        // slash of a closing nor the start of a nested opening.
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("/-/ a -/ b"), Is.EqualTo("Name(b)"), "/-/ is an opening and a slash, not a whole comment");
            Assert.That(ProofLangRuns.Code("/-/-/ b"), Is.EqualTo("Name(b)"), "the comment ends at the first closing behind the third character");
            Assert.That(ProofLangRuns.Code("/-/- x -/ b -/ c"), Is.EqualTo("Name(b) Symbol(-) Symbol(/) Name(c)"), "the slash behind the opening opens no nested comment");
            Assert.That(ProofLangRuns.Code("/---/ b"), Is.EqualTo("DocComment(/---/) Name(b)"));
            Assert.That(ProofLangRuns.Code("/-!-/ b"), Is.EqualTo("Name(b)"));
            Assert.That(ProofLangRuns.Read("/--/ b").Fault, Is.Not.Null, "a documentation comment whose text is one slash is open");
            Assert.That(ProofLangRuns.Read("/-/ b").Fault, Is.Not.Null);
            Assert.That(ProofLangRuns.Read("/-").Fault, Is.Not.Null);
            Assert.That(ProofLangRuns.Read("/- /- -/ b").Fault, Is.Not.Null, "nested and closed once");
        });
    }

    [Test]
    public void ADocumentationCommentIsATokenOfItsOwnKindTest()
    {
        var read = ProofLangRuns.Read("/-- a\n  theorem x -/\n/-! b -/\ntheorem y");

        Assert.Multiple(() =>
        {
            Assert.That(read.Tokens[0].Kind, Is.EqualTo(ProofLangTokenKind.DocComment));
            Assert.That(read.Tokens[2].Kind, Is.EqualTo(ProofLangTokenKind.ModuleDoc));
            Assert.That(read.Tokens[2].Line, Is.EqualTo(3));
            Assert.That(read.Tokens[^1].Line, Is.EqualTo(4));
            Assert.That(ProofLangRuns.Code("/-- a -/ /-! b -/ c"), Is.EqualTo("DocComment(/-- a -/) Name(c)"), "a module's documentation is skipped as a comment is");
        });
    }

    [Test]
    public void ACommentDirectlyBehindASymbolIsOneTheLexerIsNotSureOfTest()
    {
        // Lean looks for a comment where a token ends, and takes the longest token: a notation that ends in a dash would take the opening.
        Assert.Multiple(() =>
        {
            Assert.That(Comments("x +-- c\ny"), Is.EqualTo("LineComment?"));
            Assert.That(Comments("x \u2218/- c -/ y"), Is.EqualTo("BlockComment?"));
            Assert.That(Comments("x \u2218/-- c -/ y"), Is.EqualTo("DocComment?"));
            Assert.That(Comments("x <--- c\ny"), Is.EqualTo("LineComment?"), "behind the arrow as behind any symbol");
            Assert.That(Comments("x + -- c\ny /- d -/"), Is.EqualTo("LineComment BlockComment"), "behind a blank it is sure");
            Assert.That(Comments("f (-- c\n x)-- d\n [/- e -/ y],-- g\n \u27e8/- h -/ z\u27e9;-- i"), Is.EqualTo("LineComment LineComment BlockComment LineComment BlockComment LineComment"), "and behind a bracket, a comma, a semicolon");
            Assert.That(Comments("x-- c\n1-- d\n\"s\"-- e\n'c'/- f -/"), Is.EqualTo("LineComment LineComment LineComment BlockComment"), "and behind a name, a number, a string, a character");
        });
    }

    [Test]
    public void AnOpenCommentIsRefusedAtItsOpeningTest()
    {
        var fault = ProofLangRuns.Read("a\nb /- c\nd").Fault;

        Assert.Multiple(() =>
        {
            Assert.That(fault, Is.Not.Null);
            Assert.That(fault!.Value.Offset, Is.EqualTo(4));
            Assert.That(fault.Value.Line, Is.EqualTo(2));
            Assert.That(fault.Value.Code, Is.EqualTo(ProofRefusalCodes.SYNTAX_ERROR));
        });
    }

    #endregion

    #region Name Tests

    [Test]
    public void ANameIsReadWholeWithItsDotsTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("Foo.syntax x.end h' x\u2081 get! is? \u03b1.\u03b2"), Is.EqualTo("Name(Foo.syntax) Name(x.end) Name(h') Name(x\u2081) Name(get!) Name(is?) Name(\u03b1.\u03b2)"));
            Assert.That(ProofLangRuns.Code("Foo. syntax"), Is.EqualTo("Name(Foo) Symbol(.) Name(syntax)"), "a dot goes on with a name only when a part follows it directly");
            Assert.That(ProofLangRuns.Code("Foo.\nsyntax"), Is.EqualTo("Name(Foo) Symbol(.) Name(syntax)"));
            Assert.That(ProofLangRuns.Code("x.1.le"), Is.EqualTo("Name(x) Symbol(.) Number(1) Symbol(.) Name(le)"));
            Assert.That(ProofLangRuns.Code("(x).end"), Is.EqualTo("Symbol(() Name(x) Symbol()) Symbol(.) Name(end)"), "behind a bracket the word stands alone");
            Assert.That(ProofLangRuns.Code("\u03bbx"), Is.EqualTo("Symbol(\u03bb) Name(x)"), "lambda is no letter of a name");
            Assert.That(ProofLangRuns.Code("a\u2200b"), Is.EqualTo("Name(a) Symbol(\u2200) Name(b)"));
            Assert.That(ProofLangRuns.Code("\ud835\udc9c.x"), Is.EqualTo("Name(\ud835\udc9c.x)"), "a letter outside the basic plane");
        });
    }

    [Test]
    public void ANameBetweenGuillemetsIsANameWhateverItHoldsTest()
    {
        var read = ProofLangRuns.Read("\u00abrun_cmd\u00bb A.\u00abb c\u00bb.d \u00aba\"b -- c\u00bb");

        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code(read.Text), Is.EqualTo("Name(\u00abrun_cmd\u00bb) Name(A.\u00abb c\u00bb.d) Name(\u00aba\"b -- c\u00bb)"));
            Assert.That(read.Parts(read.Tokens[0]), Is.EqualTo(new[] { "run_cmd" }));
            Assert.That(read.Parts(read.Tokens[2]), Is.EqualTo(new[] { "A", "b c", "d" }));
            Assert.That(read.IsWord(read.Tokens[0]), Is.False, "a name between guillemets is no keyword");
            Assert.That(read.IsWord(read.Tokens[2]), Is.False, "nor is a name with a dot");
            Assert.That(ProofLangRuns.Code("a\u00abb\u00bb"), Is.EqualTo("Name(a) Name(\u00abb\u00bb)"), "guillemets directly behind a name start another");
            Assert.That(ProofLangRuns.Code("\u00bb"), Is.EqualTo("Symbol(\u00bb)"));
            Assert.That(ProofLangRuns.Read("x \u00abab").Fault!.Value.Offset, Is.EqualTo(2), "left open");
            Assert.That(ProofLangRuns.Read("x.\u00abab").Fault, Is.Not.Null);
        });
    }

    [Test]
    public void ANameBehindABacktickIsAValueAndNoKeywordTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("`end `Foo.bar `\u00aba b\u00bb"), Is.EqualTo("NameLiteral(`end) NameLiteral(`Foo.bar) NameLiteral(`\u00aba b\u00bb)"));
            Assert.That(ProofLangRuns.Code("``end"), Is.EqualTo("Symbol(`) Symbol(`) Name(end)"), "behind two backticks Lean reads the name with its parser: a keyword stays one");
            Assert.That(ProofLangRuns.Code("`(end)"), Is.EqualTo("Symbol(`) Symbol(() Name(end) Symbol())"));
        });
    }

    [Test]
    public void ACommandOfAHashSignIsTheLongestEntryOfTheTableTheTextStartsWithTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("#eval 1"), Is.EqualTo("HashWord(#eval) Number(1)"));
            Assert.That(ProofLangRuns.Code("#evalfoo 1"), Is.EqualTo("HashWord(#eval) Name(foo) Number(1)"), "Lean takes the token and reads a name behind it");
            Assert.That(ProofLangRuns.Code("x#print_axioms y"), Is.EqualTo("Name(x) HashWord(#print) Name(_axioms) Name(y)"));
            Assert.That(ProofLangRuns.Code("#check_failure x"), Is.EqualTo("HashWord(#check_failure) Name(x)"), "the longest entry, not the first");
            Assert.That(ProofLangRuns.Code("#check_fail x"), Is.EqualTo("HashWord(#check) Name(_fail) Name(x)"));
            Assert.That(ProofLangRuns.Code("#eval! 1"), Is.EqualTo("HashWord(#eval!) Number(1)"));
            Assert.That(ProofLangRuns.Code("#rw?? x"), Is.EqualTo("HashWord(#rw??) Name(x)"));
            Assert.That(ProofLangRuns.Code("#wit_proof_report a b"), Is.EqualTo("HashWord(#wit_proof_report) Name(a) Name(b)"), "the controller's own commands are entries");
        });
    }

    [Test]
    public void AHashSignThatStartsNoEntryOfTheTableIsASymbolTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("#s"), Is.EqualTo("Symbol(#) Name(s)"));
            Assert.That(ProofLangRuns.Code("#t + #s"), Is.EqualTo("Symbol(#) Name(t) Symbol(+) Symbol(#) Name(s)"));
            Assert.That(ProofLangRuns.Code("#\u03b1"), Is.EqualTo("Symbol(#) Name(\u03b1)"));
            Assert.That(ProofLangRuns.Code("#(s \u2229 t)"), Is.EqualTo("Symbol(#) Symbol(() Name(s) Symbol(\u2229) Name(t) Symbol())"));
            Assert.That(ProofLangRuns.Code("#[1, 2]"), Is.EqualTo("Symbol(#) Symbol([) Number(1) Symbol(,) Number(2) Symbol(])"));
            Assert.That(ProofLangRuns.Code("#v[1]"), Is.EqualTo("Symbol(#) Name(v) Symbol([) Number(1) Symbol(])"));
            Assert.That(ProofLangRuns.Code("#eva #chec"), Is.EqualTo("Symbol(#) Name(eva) Symbol(#) Name(chec)"), "a word that ends before an entry does");
            Assert.That(ProofLangRuns.Code("# eval"), Is.EqualTo("Symbol(#) Name(eval)"), "an entry is one token: a blank behind the sign makes two");
            Assert.That(ProofLangRuns.Code("#\u00abeval\u00bb"), Is.EqualTo("Symbol(#) Name(\u00abeval\u00bb)"));
            Assert.That(ProofLangRuns.Code("#"), Is.EqualTo("Symbol(#)"));
            Assert.That(ProofLangRuns.Code("5#8"), Is.EqualTo("Number(5) Symbol(#) Number(8)"));
        });
    }

    #endregion

    #region Number Tests

    [Test]
    public void ANumberIsReadAsLeanReadsOneTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("0 12 1_000 0x1F 0b10 0o17 3.14 1e5 1.5e-3 2.e3 1E+2"), Is.EqualTo("Number(0) Number(12) Number(1_000) Number(0x1F) Number(0b10) Number(0o17) Number(3.14) Number(1e5) Number(1.5e-3) Number(2.e3) Number(1E+2)"));
            Assert.That(ProofLangRuns.Code("1..5"), Is.EqualTo("Number(1) Symbol(.) Symbol(.) Number(5)"), "two dots end a number");
            Assert.That(ProofLangRuns.Code("1. x"), Is.EqualTo("Number(1.) Name(x)"), "a dot without a digit behind it belongs to the number");
            Assert.That(ProofLangRuns.Code("h.2.1 p.1"), Is.EqualTo("Name(h) Symbol(.) Number(2) Symbol(.) Number(1) Name(p) Symbol(.) Number(1)"), "behind a dot digits are the index of a field");
            Assert.That(ProofLangRuns.Code("2\u207b\u00b9"), Is.EqualTo("Number(2) Symbol(\u207b) Symbol(\u00b9)"));
            Assert.That(ProofLangRuns.Code("2x 0x1Fg 09HR"), Is.EqualTo("Number(2) Name(x) Number(0x1F) Name(g) Number(09) Name(HR)"), "a name directly behind a number is the next token, as to Lean");
        });
    }

    [Test]
    public void TheTagOfACrossReferenceIsNoNumberTest()
    {
        // Mathlib reads the tag behind these attribute words with a reader of its own; to Lean's reader of numbers 0BC3 is a binary number without a digit.
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("@[stacks 0BC3 \"(2)\", kerodon 003A]"), Is.EqualTo("Symbol(@[) Name(stacks) Tag(0BC3) String(\"(2)\") Symbol(,) Name(kerodon) Tag(003A) Symbol(])"));
            Assert.That(ProofLangRuns.Code("stacks /- a -/ 08EA"), Is.EqualTo("Name(stacks) Tag(08EA)"));
            Assert.That(ProofLangRuns.Read("@[simp 0BC3]").Fault, Is.Not.Null, "behind another word it is the number Lean refuses");
            Assert.That(ProofLangRuns.Read("@[stacks 0Belab x]").Fault, Is.Not.Null, "a tag is digits and capital letters: no keyword is spelled with them");
            Assert.That(ProofLangRuns.Code("stacks A1B2"), Is.EqualTo("Name(stacks) Name(A1B2)"), "a tag that starts with a letter is a name");
        });
    }

    [TestCase("1e", Description = "an exponent without digits")]
    [TestCase("1else", Description = "an exponent without digits, hidden in a word")]
    [TestCase("1elab x", Description = "what Lean reads on from: the e")]
    [TestCase("1e+", Description = "a sign and no digit")]
    [TestCase("0x", Description = "a radix and no digit")]
    [TestCase("0b2", Description = "a radix and a digit it does not have")]
    [TestCase("1_", Description = "an underscore without a digit behind it")]
    [TestCase("1.5_", Description = "the same in a fraction")]
    [TestCase("1.foo", Description = "a name directly behind a number's dot")]
    [TestCase("h.1x", Description = "a name directly behind the index of a field: an index and a name to Lean's parser, a number and a name to its reader of numbers")]
    [TestCase("h.1e5run_cmd x", Description = "the same, where the two readings give other words")]
    [TestCase("h.1\u00abx\u00bb", Description = "the same between guillemets")]
    public void WhatLeansReaderOfNumbersRefusesIsRefusedTest(string text)
    {
        var read = ProofLangRuns.Read("a " + text);

        Assert.Multiple(() =>
        {
            Assert.That(read.Fault, Is.Not.Null);
            Assert.That(read.Fault!.Value.Code, Is.EqualTo(ProofRefusalCodes.SYNTAX_ERROR));
            Assert.That(read.Tokens, Has.Count.GreaterThanOrEqualTo(2), "the tokens before the number are kept");
        });
    }

    #endregion

    #region Symbol Tests

    [Test]
    public void TheSymbolsOfTwoCharactersAreReadWholeTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("x := y"), Is.EqualTo("Name(x) Symbol(:=) Name(y)"));
            Assert.That(ProofLangRuns.Code("a ::= b"), Is.EqualTo("Name(a) Symbol(::) Symbol(=) Name(b)"), "the longest match: a cons and an equals sign");
            Assert.That(ProofLangRuns.Code("@[simp] @x"), Is.EqualTo("Symbol(@[) Name(simp) Symbol(]) Symbol(@) Name(x)"));
            Assert.That(ProofLangRuns.Code("\u27e8a, b\u27e9"), Is.EqualTo("Symbol(\u27e8) Name(a) Symbol(,) Name(b) Symbol(\u27e9)"));
        });
    }

    [Test]
    public void ASymbolThatEndsInADashOrASlashOpensNoCommentTest()
    {
        // Lean takes the longest token first: the arrow and the two slashes are tokens of its own.
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("x <-- y\nz"), Is.EqualTo("Name(x) Symbol(<-) Symbol(-) Name(y) Name(z)"), "an arrow and a minus, no comment");
            Assert.That(ProofLangRuns.Code("x <--- y\nz"), Is.EqualTo("Name(x) Symbol(<-) Name(z)"), "an arrow, then a comment");
            Assert.That(ProofLangRuns.Code("{x //- y -/ z}"), Is.EqualTo("Symbol({) Name(x) Symbol(//) Symbol(-) Name(y) Symbol(-) Symbol(/) Name(z) Symbol(})"), "two slashes and a minus, no comment");
            Assert.That(ProofLangRuns.Code("x <-/- y -/ z"), Is.EqualTo("Name(x) Symbol(<-) Name(z)"));
            Assert.That(ProofLangRuns.Code("x -/- y -/ z"), Is.EqualTo("Name(x) Symbol(-) Name(z)"), "a minus, then a comment");
        });
    }

    [Test]
    public void TheLineOfEveryTokenIsTheLineItStartsOnTest()
    {
        var read = ProofLangRuns.Read("a\n/- b\n c -/ d\r\n\"e\\\n  f\" g\n\u00abh\ni\u00bb j");
        var lines = read.Code.Select(at => read.Tokens[at]).ToDictionary(token => read.Span(token)[..1].ToString(), token => token.Line);

        Assert.That(lines, Is.EqualTo(new Dictionary<string, int> { ["a"] = 1, ["d"] = 3, ["\""] = 4, ["g"] = 5, ["\u00ab"] = 6, ["j"] = 7 }));
    }

    #endregion

    #region Tools

    /// <summary>The comments of a text in order, each by its kind, with a question mark behind one the lexer is not sure of.</summary>
    private static string Comments(string text)
    {
        var comments = ProofLangRuns.Read(text).Tokens.Where(token => token.Kind is ProofLangTokenKind.LineComment or ProofLangTokenKind.BlockComment or ProofLangTokenKind.DocComment);
        return string.Join(' ', comments.Select(token => $"{token.Kind}{(token.Unsure ? "?" : "")}"));
    }

    #endregion
}
