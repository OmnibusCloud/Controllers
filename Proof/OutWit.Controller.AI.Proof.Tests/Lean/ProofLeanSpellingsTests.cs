using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean;

/// <summary>
/// The comparison of the spellings the layer refuses with Lean's tokens, on readings written
/// here instead of Lean's: a refused spelling where the lexer read the same passes, one where
/// the lexer read something else (inside a longer name, a comment, a name between guillemets, a
/// longer word) is listed, and nothing behind a fault of the lexer is looked at. The comparison
/// with Lean's own reading runs on the build server.
/// </summary>
[TestFixture]
public sealed class ProofLeanSpellingsTests
{
    #region Compare Tests

    [Test]
    public void ASpellingTheLexerReadAsLeanDidIsCountedAndNotListedTest()
    {
        const string TEXT = "axiom a : True\n#eval a\nexact eval% x\n@[extern \"f\"] def b := 1\n#evalx";
        var reading = Reading(TEXT, ("axiom", 0), ("#eval", TEXT.IndexOf("#eval", StringComparison.Ordinal)), ("eval%", TEXT.IndexOf("eval%", StringComparison.Ordinal)),
            ("extern", TEXT.IndexOf("extern", StringComparison.Ordinal)), ("#eval", TEXT.LastIndexOf("#eval", StringComparison.Ordinal)));
        var (spelled, misread) = ProofLeanSpellings.Compare([("honest", TEXT)], [reading]);

        Assert.Multiple(() =>
        {
            Assert.That(misread, Is.Empty);
            Assert.That(ProofLeanSpellings.Counts(spelled), Is.EqualTo("#eval 2, axiom 1, eval% 1, extern 1"));
        });
    }

    [Test]
    public void ASpellingTheLexerReadOtherwiseIsListedTest()
    {
        const string TEXT = "x.axiom -- #eval\nexact «init»\nsyntax_of";
        var reading = Reading(TEXT, ("axiom", 2), ("#eval", TEXT.IndexOf("#eval", StringComparison.Ordinal)), ("init", TEXT.IndexOf("init", StringComparison.Ordinal)),
            ("syntax", TEXT.IndexOf("syntax", StringComparison.Ordinal)));
        var (spelled, misread) = ProofLeanSpellings.Compare([("read otherwise", TEXT)], [reading]);

        Assert.Multiple(() =>
        {
            Assert.That(misread.Select(entry => entry.Spelling), Is.EqualTo(new[] { "axiom", "#eval", "init", "syntax" }), "inside a longer name, a comment, guillemets, a longer word");
            Assert.That(misread[0].Where, Does.StartWith("read otherwise byte 2: the lexer's no token that starts there"));
            Assert.That(misread[3].Where, Does.Contain("the lexer's Name \"syntax_of\""));
            Assert.That(spelled.Values.Sum(), Is.EqualTo(4));
        });
    }

    [Test]
    public void NothingBehindAFaultOfTheLexerIsLookedAtTest()
    {
        const string TEXT = "theorem a : True := sorry\n/- an open comment\naxiom b : False";
        var (spelled, misread) = ProofLeanSpellings.Compare([("fault", TEXT)], [Reading(TEXT, ("axiom", TEXT.IndexOf("axiom", StringComparison.Ordinal)))]);

        Assert.Multiple(() =>
        {
            Assert.That(misread, Is.Empty);
            Assert.That(spelled, Is.Empty, "the text is refused whole: no token behind its fault counts");
        });
    }

    #endregion

    #region Tools

    /// <summary>A reading of a text as Lean's tool writes one, with atoms of the given spellings at the given places of the text.</summary>
    private static ProofLeanReading Reading(string text, params (string Spelling, int At)[] atoms)
    {
        var tokens = atoms.Select(atom =>
        {
            var start = Encoding.UTF8.GetByteCount(text.AsSpan(0, atom.At));
            return new object[] { start, start + Encoding.UTF8.GetByteCount(atom.Spelling), "atom" };
        });
        var line = JsonSerializer.Serialize(new { name = "", tokens, gaps = Array.Empty<int[]>(), errors = Array.Empty<object[]>() });
        using var document = JsonDocument.Parse(line);
        return new ProofLeanReading(text, document.RootElement.Clone());
    }

    #endregion
}
