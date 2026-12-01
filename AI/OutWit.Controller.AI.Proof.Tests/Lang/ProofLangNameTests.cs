using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The check of a name a caller hands in (a namespace an item opens, a theorem a manifest
/// names): one Lean name of plain parts, no keyword, at most 255 bytes.
/// </summary>
[TestFixture]
public sealed class ProofLangNameTests
{
    #region Name Tests

    [TestCase("Nat")]
    [TestCase("Real.sqrt")]
    [TestCase("Marton.pfr_conjecture")]
    [TestCase("h'")]
    [TestCase("x\u2081.get!.is?")]
    [TestCase("\u03b1.\u0393")]
    [TestCase("_private")]
    [TestCase("Foo.end", Description = "a keyword as a part of a longer name is a part")]
    [TestCase("open.x")]
    [TestCase("Nat.syntax.in")]
    [TestCase("ending", Description = "a name that only starts like a keyword")]
    public void APlainNameIsTakenAsItIsTest(string name)
    {
        var result = ProofLangSanitizer.Name(name);

        Assert.Multiple(() =>
        {
            Assert.That(result.IsAccepted, Is.True, result.Refusal?.Reason);
            Assert.That(result.Value!.Value, Is.EqualTo(name));
            Assert.That(result.Value.ToString(), Is.EqualTo(name));
        });
    }

    [TestCase("", ProofRefusalCodes.SYNTAX_ERROR)]
    [TestCase("a b", ProofRefusalCodes.SYNTAX_ERROR, Description = "two names")]
    [TestCase("a..b", ProofRefusalCodes.SYNTAX_ERROR)]
    [TestCase(".a", ProofRefusalCodes.SYNTAX_ERROR)]
    [TestCase("a.", ProofRefusalCodes.SYNTAX_ERROR)]
    [TestCase("1a", ProofRefusalCodes.SYNTAX_ERROR)]
    [TestCase("a.1", ProofRefusalCodes.SYNTAX_ERROR, Description = "a number is no part of a name a caller hands in")]
    [TestCase("a-b", ProofRefusalCodes.SYNTAX_ERROR)]
    [TestCase("a in", ProofRefusalCodes.SYNTAX_ERROR)]
    [TestCase("\u00aba\u00bb", ProofRefusalCodes.SYNTAX_ERROR, Description = "nothing between guillemets")]
    [TestCase("a.\u00abb c\u00bb", ProofRefusalCodes.SYNTAX_ERROR)]
    [TestCase("\u03bb", ProofRefusalCodes.SYNTAX_ERROR, Description = "lambda is no letter of a name")]
    [TestCase("_root_", ProofRefusalCodes.SYNTAX_ERROR)]
    [TestCase("_root_.Nat", ProofRefusalCodes.SYNTAX_ERROR, Description = "a name is given as it is, not from the root")]
    [TestCase("in", ProofRefusalCodes.SYNTAX_ERROR, Description = "it would make the line of opened namespaces a prefix")]
    [TestCase("hiding", ProofRefusalCodes.SYNTAX_ERROR)]
    [TestCase("scoped", ProofRefusalCodes.COMMAND_NOT_ALLOWED)]
    [TestCase("by", ProofRefusalCodes.SYNTAX_ERROR)]
    [TestCase("sorry", ProofRefusalCodes.SYNTAX_ERROR)]
    [TestCase("end", ProofRefusalCodes.COMMAND_NOT_ALLOWED)]
    [TestCase("open", ProofRefusalCodes.COMMAND_NOT_ALLOWED)]
    [TestCase("theorem", ProofRefusalCodes.COMMAND_NOT_ALLOWED)]
    [TestCase("axiom", ProofRefusalCodes.COMMAND_NOT_ALLOWED)]
    [TestCase("run_cmd", ProofRefusalCodes.COMMAND_NOT_ALLOWED)]
    [TestCase("private", ProofRefusalCodes.COMMAND_NOT_ALLOWED)]
    [TestCase("a\nb", ProofRefusalCodes.CHARACTER_NOT_ALLOWED)]
    [TestCase("a\r\nb", ProofRefusalCodes.CHARACTER_NOT_ALLOWED, Description = "a line end is no part of a name, in either form")]
    [TestCase("a\tb", ProofRefusalCodes.CHARACTER_NOT_ALLOWED)]
    [TestCase("a\u200bb", ProofRefusalCodes.CHARACTER_NOT_ALLOWED)]
    [TestCase("\u202enat", ProofRefusalCodes.CHARACTER_NOT_ALLOWED)]
    public void WhatIsNoPlainNameIsRefusedTest(string name, string code)
    {
        var result = ProofLangSanitizer.Name(name);

        Assert.That(result.IsAccepted, Is.False);
        ProofLangRuns.Hold(result.Refusal, name);
        Assert.Multiple(() =>
        {
            Assert.That(result.Refusal!.Code, Is.EqualTo(code), result.Refusal.Reason);
            Assert.That(result.Refusal.Line, Is.EqualTo(0), "a name has no lines");
            Assert.That(result.Refusal.Construct, Is.EqualTo(OutWit.Controller.AI.Proof.Model.Export.ProofExportText.Token(name)), "the name, as it may be shown");
        });
    }

    [Test]
    public void ANameHasAtMostTwoHundredFiftyFiveBytesTest()
    {
        var parts = string.Join('.', Enumerable.Repeat("abcdefg", 32));
        var greek = new string('\u03b1', 127);

        Assert.Multiple(() =>
        {
            Assert.That(parts, Has.Length.EqualTo(ProofLangLimits.NAME_BYTES));
            Assert.That(ProofLangSanitizer.Name(parts).IsAccepted, Is.True);
            Assert.That(ProofLangSanitizer.Name(parts + "h").Refusal!.Code, Is.EqualTo(ProofRefusalCodes.TEXT_TOO_LONG));
            Assert.That(ProofLangSanitizer.Name(greek).IsAccepted, Is.True, "254 bytes");
            Assert.That(ProofLangSanitizer.Name(greek + "\u03b1").Refusal!.Code, Is.EqualTo(ProofRefusalCodes.TEXT_TOO_LONG), "256 bytes in 128 characters");
            Assert.That(ProofLangSanitizer.Name(new string('a', 1_000_000)).Refusal!.Construct, Has.Length.EqualTo(64));
        });
    }

    #endregion
}
