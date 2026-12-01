using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The splitter: a command starts at every command keyword outside a comment and a string,
/// whatever brackets are open; <c>open ... in</c> and <c>set_option ... in</c> are prefixes and
/// start none; what stands before a keyword (a documentation comment, attributes, modifiers,
/// prefixes) belongs to its command.
/// </summary>
[TestFixture]
public sealed class ProofLangSplitterTests
{
    #region Split Tests

    [Test]
    public void ACommandStartsAtEveryCommandKeywordTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Heads("theorem a : True := trivial\ndef b := 1\n#eval b\nend"), Is.EqualTo("theorem def #eval end"));
            Assert.That(Heads("theorem a : f (x\ndef b := [1\ninstance : C := \u27e8{ y with\nvariable (n"), Is.EqualTo("theorem def instance variable"), "no bracket hides a keyword");
            Assert.That(Heads("theorem a : True := by simp; namespace B universe u"), Is.EqualTo("theorem namespace universe"), "nor does the middle of a line");
            Assert.That(Heads("by simp"), Is.Empty);
            Assert.That(Heads("-- theorem\n/- def -/ \"axiom\" \u00abend\u00bb Foo.section x.open `variable r#\"import\"#"), Is.Empty, "text is no keyword");
            Assert.That(Heads("gen_injective_theorems% Foo compile_inductive% Bar"), Is.EqualTo("gen_injective_theorems compile_inductive"), "a keyword with a percent sign");
            Assert.That(Heads("gen_injective_theorems Foo"), Is.Empty, "and no keyword without it");
            Assert.That(Heads("unlock_limits in theorem a : True := trivial"), Is.EqualTo("unlock_limits theorem"));
        });
    }

    [Test]
    public void OpenAndSetOptionArePrefixesWhenAnInFollowsBeforeTheNextKeywordTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Heads("theorem a : True := by\n  open Nat in simp\n  set_option pp.all true in rfl"), Is.EqualTo("theorem"));
            Assert.That(Heads("open Nat Real\ntheorem a : (x \u2208 s) := trivial"), Is.EqualTo("open theorem"), "no in before the next keyword: a command");
            Assert.That(Heads("open Nat\ntheorem a : \u2200 x in s, True := trivial"), Is.EqualTo("open theorem"), "an in behind the next keyword is not the word's");
            Assert.That(Heads("set_option maxHeartbeats 5\ndef a := 1"), Is.EqualTo("set_option def"));
            Assert.That(Heads("open Nat hiding add renaming mul \u2192 times in\ntheorem a : True := trivial"), Is.EqualTo("theorem"));
            Assert.That(Heads("open Nat #eval 1 in"), Is.EqualTo("open #eval"), "a command of a hash sign ends the look for an in");
            Assert.That(Heads("open A in open B in set_option x 1 in example : True := trivial"), Is.EqualTo("example"));
            Assert.That(Heads("open"), Is.EqualTo("open"));
        });
    }

    [Test]
    public void WhatStandsBeforeAKeywordBelongsToItsCommandTest()
    {
        var text = ProofLangRuns.Read("/-- doc -/\n@[simp, to_additive (attr := simp) foo]\nprivate noncomputable def a := 1\nopen Nat in set_option x 1 in\n@[ext] theorem b : True := trivial\nlocal notation \"x\" => 1\ninstance : C := c");
        var commands = ProofLangSplitter.Split(text);

        Assert.Multiple(() =>
        {
            Assert.That(commands.Select(command => text.Span(text.CodeToken(command.Head)).ToString()), Is.EqualTo(new[] { "def", "theorem", "notation", "instance" }));
            Assert.That(commands.Select(command => text.CodeToken(command.Start).Line), Is.EqualTo(new[] { 1, 4, 6, 7 }), "a command starts with the first thing before its keyword");

            Assert.That(commands[0].Start, Is.EqualTo(0));
            Assert.That(text.CodeToken(commands[0].Doc).Kind, Is.EqualTo(ProofLangTokenKind.DocComment));
            Assert.That(text.Span(text.CodeToken(commands[0].Attributes)).ToString(), Is.EqualTo("@["));
            Assert.That(text.Span(text.CodeToken(commands[0].Modifier)).ToString(), Is.EqualTo("private"), "the first of the modifiers");
            Assert.That(commands[0].Prefix, Is.EqualTo(-1));

            Assert.That(text.Span(text.CodeToken(commands[1].Prefix)).ToString(), Is.EqualTo("open"), "the first of the prefixes");
            Assert.That(text.Span(text.CodeToken(commands[1].Attributes)).ToString(), Is.EqualTo("@["));
            Assert.That(commands[1].Doc, Is.EqualTo(-1));

            Assert.That(text.Span(text.CodeToken(commands[2].Modifier)).ToString(), Is.EqualTo("local"));
            Assert.That(commands[3] with { Head = 0, Start = 0 }, Is.EqualTo(new ProofLangCommand(0, 0, -1, -1, -1, -1)), "nothing before the last keyword");
        });
    }

    [Test]
    public void ABracketThatClosesNoAttributesBelongsToTheCommandBeforeTest()
    {
        var text = ProofLangRuns.Read("def a := [1, 2]\ntheorem b : True := trivial\ndef c := x[i]\n@[simp] theorem d : True := trivial");
        var commands = ProofLangSplitter.Split(text);

        Assert.Multiple(() =>
        {
            Assert.That(commands.Select(command => text.CodeToken(command.Start).Line), Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(commands.Select(command => command.Attributes >= 0), Is.EqualTo(new[] { false, false, false, true }));
        });
    }

    [Test]
    public void ATextBeforeItsFirstCommandBelongsToNoCommandTest()
    {
        var text = ProofLangRuns.Read("foo bar\n/-- doc -/ theorem a : True := trivial");
        var commands = ProofLangSplitter.Split(text);

        Assert.Multiple(() =>
        {
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0].Start, Is.EqualTo(2), "behind the two names");
            Assert.That(ProofLangSplitter.Split(ProofLangRuns.Read("")), Is.Empty);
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
