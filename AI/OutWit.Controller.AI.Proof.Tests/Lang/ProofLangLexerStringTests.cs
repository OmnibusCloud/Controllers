using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The lexer on what stands between quotes: strings with their escapes and gaps, interpolated
/// strings, raw strings, and the apostrophe, which is a character literal, a part of a name or
/// a part of a notation.
/// </summary>
[TestFixture]
public sealed class ProofLangLexerStringTests
{
    #region String Tests

    [Test]
    public void AStringEndsAtItsFirstQuoteThatIsNotEscapedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("a \"b -- c /- d\" e"), Is.EqualTo("Name(a) String(\"b -- c /- d\") Name(e)"), "a comment's opening in a string opens none");
            Assert.That(ProofLangRuns.Code("\"a\\\"\" b \"c\""), Is.EqualTo("String(\"a\\\"\") Name(b) String(\"c\")"), "an escaped quote, then the closing one");
            Assert.That(ProofLangRuns.Code("\"a\\\\\" b \"c\""), Is.EqualTo("String(\"a\\\\\") Name(b) String(\"c\")"), "an escaped backslash, then the closing quote");
            Assert.That(ProofLangRuns.Code("\"\\n\\t\\r\\'\\x41\\u03b1\" b"), Is.EqualTo("String(\"\\n\\t\\r\\'\\x41\\u03b1\") Name(b)"));
            Assert.That(ProofLangRuns.Code("\"a\nb\" c"), Is.EqualTo("String(\"a\nb\") Name(c)"), "a string may run over lines");
            Assert.That(ProofLangRuns.Code("\"\""), Is.EqualTo("String(\"\")"));
        });
    }

    [Test]
    public void AGapContinuesAStringOnTheNextLineTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("\"a\\\n   b\" c"), Is.EqualTo("String(\"a\\\n   b\") Name(c)"));
            Assert.That(ProofLangRuns.Code("\"a\\\r\n   b\" c"), Is.EqualTo("String(\"a\\\r\n   b\") Name(c)"), "a carriage return and a line feed are one line end");
            Assert.That(ProofLangRuns.Read("\"a\\\n\n b\" c").Fault, Is.Not.Null, "a second line end in the gap: Lean refuses it");
            Assert.That(ProofLangRuns.Read("\"a\\\n \r\n b\" c").Fault, Is.Not.Null);
        });
    }

    [TestCase("\"a\\q b\"", 2, Description = "an escape Lean does not have: Lean reads on from it, as code")]
    [TestCase("\"a\\x4\"", 2, Description = "one hexadecimal digit of two")]
    [TestCase("\"a\\u00e\"", 2, Description = "three of four")]
    [TestCase("\"a\\ b\"", 2, Description = "a backslash before a blank")]
    [TestCase("\"abc", 0, Description = "left open")]
    [TestCase("\"abc\\\"", 0, Description = "left open behind an escaped quote")]
    [TestCase("\"abc\\", 4, Description = "ends in a backslash")]
    public void AStringLeanCannotReadIsRefusedTest(string text, int offset)
    {
        var fault = ProofLangRuns.Read(text).Fault;

        Assert.Multiple(() =>
        {
            Assert.That(fault, Is.Not.Null);
            Assert.That(fault!.Value.Offset, Is.EqualTo(offset));
            Assert.That(fault.Value.Code, Is.EqualTo(ProofRefusalCodes.SYNTAX_ERROR));
        });
    }

    [Test]
    public void AStringWithABraceIsOneTheLexerIsNotSureOfTest()
    {
        // Text or code, by the command that holds it: the lexer reads on, and says so.
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("\"a {b} c\" d"), Is.EqualTo("String(\"a {b} c\")? Name(d)"));
            Assert.That(ProofLangRuns.Code("\"{\" b \"}\""), Is.EqualTo("String(\"{\")? Name(b) String(\"}\")"));
            Assert.That(ProofLangRuns.Code("\"a \\{ b\" c"), Is.EqualTo("String(\"a \\{ b\")? Name(c)"), "an escape of an interpolated string only");
            Assert.That(ProofLangRuns.Code("\"a } b\" c"), Is.EqualTo("String(\"a } b\") Name(c)"), "a closing brace alone opens nothing");
        });
    }

    #endregion

    #region Interpolated String Tests

    [Test]
    public void ABraceInAnInterpolatedStringOpensCodeTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("s!\"a {b + 1} c\" d"), Is.EqualTo("Name(s!) StringPiece(\"a {)? Name(b) Symbol(+) Number(1) StringPiece(} c\")? Name(d)"));
            Assert.That(ProofLangRuns.Code("m!\"{x}{y}\""), Is.EqualTo("Name(m!) StringPiece(\"{)? Name(x) StringPiece(}{)? Name(y) StringPiece(}\")?"));
            Assert.That(ProofLangRuns.Code("f!\"plain\" d"), Is.EqualTo("Name(f!) String(\"plain\") Name(d)"), "without a brace it is a string like any other");
            Assert.That(ProofLangRuns.Code("s! \"a {b}\""), Is.EqualTo("Name(s!) String(\"a {b}\")?"), "only directly behind the word");
            Assert.That(ProofLangRuns.Code("x!\"a {b}\""), Is.EqualTo("Name(x!) String(\"a {b}\")?"), "and only behind the three words");
        });
    }

    [Test]
    public void TheCodeOfAnInterpolatedStringHoldsStringsCommentsAndBracesOfItsOwnTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("s!\"{ \"}\" }\" d"), Is.EqualTo("Name(s!) StringPiece(\"{)? String(\"}\") StringPiece(}\")? Name(d)"), "a brace in a string of the code closes nothing");
            Assert.That(ProofLangRuns.Code("s!\"{ {x} }\" d"), Is.EqualTo("Name(s!) StringPiece(\"{)? Symbol({) Name(x) Symbol(}) StringPiece(}\")? Name(d)"), "braces of the code nest");
            Assert.That(ProofLangRuns.Code("s!\"{ '}' }\" d"), Is.EqualTo("Name(s!) StringPiece(\"{)? Character('}') StringPiece(}\")? Name(d)"));
            Assert.That(ProofLangRuns.Code("s!\"{ /- } -/ x }\" d"), Is.EqualTo("Name(s!) StringPiece(\"{)? Name(x) StringPiece(}\")? Name(d)"));
            Assert.That(ProofLangRuns.Code("s!\"{ s!\"{y}\" }\" d"), Is.EqualTo("Name(s!) StringPiece(\"{)? Name(s!) StringPiece(\"{)? Name(y) StringPiece(}\")? StringPiece(}\")? Name(d)"), "an interpolated string inside another");
            Assert.That(ProofLangRuns.Code("s!\"a \\{ b\" c"), Is.EqualTo("Name(s!) String(\"a \\{ b\")? Name(c)"), "an escaped brace opens no code, and Lean's plain reading stops at it");
        });
    }

    [TestCase("s!\"{ x \"", Description = "the brace is never closed: the quote opens a string of the code")]
    [TestCase("s!\"{ x", Description = "the text ends in the code")]
    [TestCase("s!\"a {x} b", Description = "the text ends in the string's text behind the code")]
    [TestCase("s!\"{ -- }\"", Description = "a line comment in the code takes the brace and the quote")]
    public void AnInterpolatedStringLeftOpenIsRefusedAtItsQuoteTest(string text)
    {
        var fault = ProofLangRuns.Read("a\n" + text).Fault;

        Assert.Multiple(() =>
        {
            Assert.That(fault, Is.Not.Null);
            Assert.That(fault!.Value.Line, Is.EqualTo(2));
            Assert.That(fault.Value.Offset, Is.GreaterThanOrEqualTo(4), "at a quote of the string, never before it");
        });
    }

    #endregion

    #region Raw String Tests

    [Test]
    public void ARawStringEndsAtAQuoteWithItsHashesTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("r\"a\\\" b"), Is.EqualTo("RawString(r\"a\\\") Name(b)"), "no escape in a raw string");
            Assert.That(ProofLangRuns.Code("r#\"a \" b\"# c"), Is.EqualTo("RawString(r#\"a \" b\"#) Name(c)"));
            Assert.That(ProofLangRuns.Code("r##\"a \"# b\"## c"), Is.EqualTo("RawString(r##\"a \"# b\"##) Name(c)"), "one hash where two are asked for is text");
            Assert.That(ProofLangRuns.Code("r#\"a\"\"# c"), Is.EqualTo("RawString(r#\"a\"\"#) Name(c)"), "a quote, then the quote that ends it");
            Assert.That(ProofLangRuns.Code("r#\"a {b}\"# c"), Is.EqualTo("RawString(r#\"a {b}\"#) Name(c)"), "a brace in a raw string is text, with certainty");
            Assert.That(ProofLangRuns.Code("r #\"a\""), Is.EqualTo("Name(r) Symbol(#) String(\"a\")"), "an r apart is a name");
            Assert.That(ProofLangRuns.Code("bar\"a\""), Is.EqualTo("Name(bar) String(\"a\")"), "an r inside a name is the name's");
            Assert.That(ProofLangRuns.Code("r#x"), Is.EqualTo("Name(r) Symbol(#) Name(x)"));
            Assert.That(ProofLangRuns.Code("r#eval"), Is.EqualTo("Name(r) HashWord(#eval)"));
            Assert.That(ProofLangRuns.Read("r#\"a\" b").Fault!.Value.Offset, Is.EqualTo(0), "left open: the hash is missing");
            Assert.That(ProofLangRuns.Read("x r\"a").Fault!.Value.Offset, Is.EqualTo(2));
        });
    }

    #endregion

    #region Apostrophe Tests

    [Test]
    public void ACharacterLiteralIsOneCharacterOrOneEscapeTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("f 'a' '\"' '\\'' '\\\\' '\\n' '\\x41' '\\u03b1' '\u03b1' b"), Is.EqualTo("Name(f) Character('a') Character('\"') Character('\\'') Character('\\\\') Character('\\n') Character('\\x41') Character('\\u03b1') Character('\u03b1') Name(b)"));
            Assert.That(ProofLangRuns.Code("f '\"' run_cmd \"x\""), Is.EqualTo("Name(f) Character('\"') Name(run_cmd) String(\"x\")"), "a quote as a character opens no string");
            Assert.That(ProofLangRuns.Code("('a')"), Is.EqualTo("Symbol(() Character('a') Symbol())"));
            Assert.That(ProofLangRuns.Code("h' h'' x'y"), Is.EqualTo("Name(h') Name(h'') Name(x'y)"), "an apostrophe inside a name is the name's");
        });
    }

    [Test]
    public void AnApostropheBehindItsSymbolBelongsToTheNotationTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Code("f \u207b\u00b9' s"), Is.EqualTo("Name(f) Symbol(\u207b) Symbol(\u00b9) Symbol(') Name(s)"), "the preimage");
            Assert.That(ProofLangRuns.Code("\u2211' i, f i"), Is.EqualTo("Symbol(\u2211) Symbol(') Name(i) Symbol(,) Name(f) Name(i)"));
            Assert.That(ProofLangRuns.Code("a[i]'h'"), Is.EqualTo("Name(a) Symbol([) Name(i) Symbol(]) Symbol(') Name(h')"), "an index with its proof");
            Assert.That(ProofLangRuns.Code("\u03a3' x, p \u00d7' q \u2295' r"), Is.EqualTo("Symbol(\u03a3) Symbol(') Name(x) Symbol(,) Name(p) Symbol(\u00d7) Symbol(') Name(q) Symbol(\u2295) Symbol(') Name(r)"), "Lean's own pair, product and sum of propositions");
            Assert.That(ProofLangRuns.Code("f\u27e6n\u27e7' \u03a3\u2097' i, a \u2218' b \u227a'[m] c \u227c'[m] d"), Does.Not.Contain("?"), "Mathlib's shift of a morphism, lexicographic sum, dependent composition and orders of monomials");
            Assert.That(ProofLangRuns.Code("\u2200' x =' y"), Is.EqualTo("Symbol(\u2200) Symbol(')? Name(x) Symbol(=) Symbol(')? Name(y)"), "a notation that holds only where its namespace is opened: the text does not say");
            Assert.That(ProofLangRuns.Code("a[i]'\"' x \""), Is.EqualTo("Name(a) Symbol([) Name(i) Symbol(]) Symbol(')? String(\"' x \")"), "a quote behind the notation's apostrophe: a character to one reading, the start of a string to the other");
            Assert.That(ProofLangRuns.Code("f '' s"), Is.EqualTo("Name(f) Symbol('') Name(s)"), "the image: two apostrophes are a symbol");
            Assert.That(ProofLangRuns.Code("f ''a' s"), Is.EqualTo("Name(f) Symbol('') Name(a') Name(s)"), "and no character literal starts at the second");
        });
    }

    [Test]
    public void AnApostropheThatIsNeitherIsRefusedOrNotSureTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Read("f 'ab").Fault!.Value.Offset, Is.EqualTo(2), "behind a blank Lean reads a character literal, and fails");
            Assert.That(ProofLangRuns.Read("f '").Fault, Is.Not.Null);
            Assert.That(ProofLangRuns.Read("f '\\q'").Fault, Is.Not.Null);
            Assert.That(ProofLangRuns.Read("2'ab").Fault, Is.Not.Null);
            Assert.That(ProofLangRuns.Code("x %' y"), Is.EqualTo("Name(x) Symbol(%) Symbol(')? Name(y)"), "behind another symbol: a notation of a library, or Lean's error");
            Assert.That(ProofLangRuns.Code("x %'\"' y"), Is.EqualTo("Name(x) Symbol(%) Character('\"')? Name(y)"), "a quote as a character behind a symbol: a string to a library that has the notation");
            Assert.That(ProofLangRuns.Code("(f '\"')"), Does.Not.Contain("?"), "behind a blank it is sure");
            Assert.That(ProofLangRuns.Code("['\"', '{']"), Does.Not.Contain("?"), "and behind a bracket or a comma");
        });
    }

    #endregion
}
