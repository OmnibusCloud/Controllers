using System.Text;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Runs of the language layer as the tests make them, and what holds of every reading and every
/// refusal whatever the text was: the tokens are the text, a refusal has a code of the contract,
/// a reason of one short plain line and a construct of 64 characters at most.
/// </summary>
internal static class ProofLangRuns
{
    #region Constants

    /// <summary>The challenge the solutions of the tests are written for.</summary>
    public const string CHALLENGE = "theorem foo (n : Nat) : n + 0 = n := by sorry";

    /// <summary>A solution of that challenge that is a declaration.</summary>
    public const string DECLARATION = "theorem foo (n : Nat) : n + 0 = n := by simp";

    /// <summary>The modules a module of the tests may import.</summary>
    public static readonly string[] IMPORTS = ["Mathlib", "Mathlib.Data.Real.Basic", "Statements"];

    /// <summary>The most characters of a refusal's reason: a few sentences, no text.</summary>
    public const int REASON_CHARACTERS = 320;

    /// <summary>The most characters of what a refusal shows of the text.</summary>
    public const int CONSTRUCT_CHARACTERS = 64;

    #endregion

    #region Functions

    /// <summary>Reads a text and holds the reading to what every reading keeps.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The reading.</returns>
    public static ProofLangText Read(string text)
    {
        var read = ProofLangLexer.Read(text);
        Hold(read);
        return read;
    }

    /// <summary>
    /// Holds a reading: its tokens stand one behind the other without a gap, each on the line
    /// it starts on, and are the text when nothing stopped the reading.
    /// </summary>
    /// <param name="read">The reading.</param>
    public static void Hold(ProofLangText read)
    {
        var place = 0;
        var line = 1;
        foreach (var token in read.Tokens)
        {
            if (token.Offset != place || token.Length <= 0 || token.Line != line)
                Assert.Fail($"the token {token} does not stand at {place} on line {line}: {Shown(read.Text)}");

            line += read.Text.AsSpan(token.Offset, token.Length).Count('\n');
            place = token.End;
        }

        if (read.Fault == null && place != read.Text.Length)
            Assert.Fail($"the tokens end at {place} of {read.Text.Length}: {Shown(read.Text)}");

        // A fault stands where the stretch that could not be read starts: for a string whose brace is left open, at its quote.
        if (read.Fault is { } fault && (fault.Offset < 0 || fault.Offset + fault.Length > read.Text.Length || fault.Line < 1 || fault.Code != ProofRefusalCodes.SYNTAX_ERROR
                                        || fault.Line != 1 + read.Text.AsSpan(0, fault.Offset).Count('\n')))
            Assert.Fail($"the fault {fault} is not a stretch of the text on its line: {Shown(read.Text)}");
    }

    /// <summary>The tokens Lean's parser sees, each as its kind and its text, with a question mark behind one the lexer is not sure of.</summary>
    /// <param name="text">The text.</param>
    /// <returns>For example <c>Name(foo) Symbol(:=) Number(1)</c>.</returns>
    public static string Code(string text)
    {
        var read = Read(text);
        return string.Join(' ', read.Code.Select(at => read.Tokens[at]).Select(token => $"{token.Kind}({read.Span(token)}){(token.Unsure ? "?" : "")}"));
    }

    /// <summary>Checks a challenge.</summary>
    /// <param name="text">The challenge.</param>
    /// <returns>The result, held to what every result keeps.</returns>
    public static ProofLangResult<ProofLangChallenge> Challenge(string text = CHALLENGE)
    {
        var result = ProofLangSanitizer.Challenge(text);
        Hold(result.Refusal, text);
        Assert.That(result.IsAccepted, Is.EqualTo(result.Refusal == null));
        return result;
    }

    /// <summary>Checks a solution of the tests' challenge.</summary>
    /// <param name="text">The solution.</param>
    /// <returns>The result, held to what every result keeps.</returns>
    public static ProofLangResult<ProofLangSolution> Solution(string text)
    {
        var result = ProofLangSanitizer.Solution(ProofLangSanitizer.Challenge(CHALLENGE).Value!, text);
        Hold(result.Refusal, text);
        return result;
    }

    /// <summary>Checks a module that may import the tests' modules.</summary>
    /// <param name="text">The module.</param>
    /// <returns>The result, held to what every result keeps.</returns>
    public static ProofLangResult<ProofLangModule> Module(string text)
    {
        var result = ProofLangSanitizer.Module(text, IMPORTS);
        Hold(result.Refusal, text);
        return result;
    }

    /// <summary>Holds a result to be the refusal expected.</summary>
    /// <param name="refusal">The refusal of the result.</param>
    /// <param name="code">The code.</param>
    /// <param name="line">The line.</param>
    /// <param name="construct">What the refusal shows of the text.</param>
    public static void Refused(ProofRefusalData? refusal, string code, int line, string construct)
    {
        Assert.That(refusal, Is.Not.Null, $"accepted, where {code} was expected");
        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Code, Is.EqualTo(code), refusal.Reason);
            Assert.That(refusal.Line, Is.EqualTo(line), "the line");
            Assert.That(refusal.Construct, Is.EqualTo(construct), "the construct");
        });
    }

    /// <summary>
    /// Holds a refusal to what every refusal keeps: a code of the contract, a reason of one short
    /// plain line that holds nothing of the text, a construct of 64 characters at most.
    /// </summary>
    /// <param name="refusal">The refusal; null: the text was accepted, and nothing is held.</param>
    /// <param name="text">The text it is about.</param>
    public static void Hold(ProofRefusalData? refusal, string text)
    {
        if (refusal == null)
            return;

        var lines = text.AsSpan().Count('\n') + 1;
        if (!ProofRefusalCodes.All.Contains(refusal.Code))
            Assert.Fail($"a code outside the contract: {refusal.Code}");

        if (refusal.Reason.Length is 0 or > REASON_CHARACTERS || refusal.Reason.Any(character => character is < ' ' or > '~'))
            Assert.Fail($"a reason that is no short plain line: {refusal.Reason}");

        if (refusal.Construct.Length > CONSTRUCT_CHARACTERS || refusal.Construct.Any(char.IsControl))
            Assert.Fail($"a construct that is not one short plain line: {Shown(refusal.Construct)}");

        if (refusal.Line < 0 || refusal.Line > lines || refusal.Row != 0 || refusal.Id.Length != 0 || refusal.Field.Length != 0)
            Assert.Fail($"a refusal out of its text: {refusal}, line {refusal.Line} of {lines}");
    }

    /// <summary>A text on one line, for a message of a test.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text with its line ends and its characters outside ASCII written as escapes, cut to 200 characters.</returns>
    public static string Shown(string text)
    {
        var shown = new StringBuilder();
        foreach (var character in text.Length > 200 ? text[..200] : text)
            shown.Append(character is >= ' ' and <= '~' ? character.ToString() : $"\\u{(int)character:x4}");

        return shown.ToString();
    }

    #endregion
}
