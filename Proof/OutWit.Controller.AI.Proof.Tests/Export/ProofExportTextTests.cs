using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Tests.Export;

/// <summary>
/// What a refusal may show of an export (one token, cut short, on one plain line), and the
/// reading of a string written with escapes, held to the runtime's own reading of the same string.
/// </summary>
[TestFixture]
public sealed class ProofExportTextTests
{
    #region Constants

    private const int SEED = 20261203;
    private const int ROUNDS = 5_000;

    #endregion

    #region Token Tests

    [Test]
    public void AShortTokenIsShownAsItIsTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofExportText.Token("Marton.pfr_conjecture"u8), Is.EqualTo("Marton.pfr_conjecture"));
            Assert.That(ProofExportText.Token(Encoding.UTF8.GetBytes("\u03b1.th\u00e9or\u00e8me \ud83d\ude00")), Is.EqualTo("\u03b1.th\u00e9or\u00e8me \ud83d\ude00"));
            Assert.That(ProofExportText.Token(""u8), Is.Empty);
            Assert.That(ProofExportText.Token(new string('k', 64)), Is.EqualTo(new string('k', 64)));
        });
    }

    [Test]
    public void ALongTokenIsCutToSixtyFourCharactersTest()
    {
        var pairs = string.Concat(Enumerable.Repeat("\ud83d\ude00", 40));

        Assert.Multiple(() =>
        {
            Assert.That(ProofExportText.Token(new string('k', 65)), Is.EqualTo(new string('k', 61) + "..."));
            Assert.That(ProofExportText.Token(Encoding.UTF8.GetBytes(new string('k', 100_000))), Is.EqualTo(new string('k', 61) + "..."));
            Assert.That(ProofExportText.Token(pairs), Has.Length.EqualTo(63), "a pair is never cut in half: thirty pairs and the mark");
            Assert.That(ProofExportText.Token(pairs), Does.EndWith("\ud83d\ude00..."));
            Assert.That(ProofExportText.Token("x" + pairs), Has.Length.EqualTo(64));
        });
    }

    [Test]
    public void WhatWouldBreakTheLineOrHideTextIsShownAsABlankTest()
    {
        var hidden = new[]
        {
            0x00, 0x09, 0x0A, 0x0D, 0x1B, 0x7F, 0x85, 0x9F, 0xA0, 0xAD, 0x061C, 0x1680, 0x180E, 0x2000, 0x200A, 0x200B, 0x200E, 0x200F, 0x2028, 0x2029, 0x202A, 0x202E,
            0x202F, 0x205F, 0x2060, 0x2066, 0x2069, 0x3000, 0xFEFF, 0xFFF9, 0xFFFD, 0xE0001, 0xE007F
        };
        var shown = new[] { 0x20, 0x7E, 0xA1, 0x3B1, 0x2010, 0x2027, 0x2030, 0x205E, 0x2200, 0x2FFF, 0x3001, 0x4E2D, 0x1F600 };

        Assert.Multiple(() =>
        {
            foreach (var scalar in hidden)
                Assert.That(ProofExportText.Token("a" + char.ConvertFromUtf32(scalar) + "b"), Is.EqualTo("a b"), $"U+{scalar:X4}");
            foreach (var scalar in shown)
                Assert.That(ProofExportText.Token(Encoding.UTF8.GetBytes("a" + char.ConvertFromUtf32(scalar) + "b")), Is.EqualTo("a" + char.ConvertFromUtf32(scalar) + "b"), $"U+{scalar:X4}");

            Assert.That(ProofExportText.Token(new string([(char)0xD83D, 'x', (char)0xDE00])), Is.EqualTo(" x "), "half of a pair alone");
            Assert.That(ProofExportText.Token([(byte)'a', 0xFF, 0xC3, (byte)'b', 0xE2, 0x82]), Is.EqualTo("a  b "), "bytes that are no UTF-8");
        });
    }

    #endregion

    #region Escape Tests

    [Test]
    public void AnEscapedStringReadsAsTheRuntimeReadsItTest()
    {
        var random = new Random(SEED);
        var alphabet = new[] { "a", "Z", "0", " ", "\"", "\\", "/", "\b", "\f", "\n", "\r", "\t", "\0", "\u001F", "\u007F", "\u00e9", "\u03b1", "\u2028", "\ufffd", "\ud83d\ude00", "\udbff\udfff" };
        var target = new byte[4_096];

        for (var round = 0; round < ROUNDS; round++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(12)).Select(_ => alphabet[random.Next(alphabet.Length)]));
            var raw = Escaped(text, random);

            Assert.That(ProofExportText.TryUnescape(raw, target, out var written), Is.True, text);
            Assert.That(written, Is.LessThanOrEqualTo(raw.Length));
            Assert.That(Encoding.UTF8.GetString(target, 0, written), Is.EqualTo(text));
            Assert.That(JsonSerializer.Deserialize<string>("\"" + Encoding.UTF8.GetString(raw) + "\""), Is.EqualTo(text), "the test's own escaping");
        }
    }

    [TestCase("\\ud83d")]
    [TestCase("\\ude00")]
    [TestCase("\\ude00\\ud83d")]
    [TestCase("\\ud83dx")]
    [TestCase("\\ud83d\\n")]
    [TestCase("\\ud83d\\u0041")]
    [TestCase("a\\ud83d")]
    [TestCase("\\ud83d\\ud83d\\ude00")]
    public void HalfOfASurrogatePairAloneIsRefusedTest(string raw)
    {
        Assert.That(ProofExportText.TryUnescape(Encoding.ASCII.GetBytes(raw), new byte[64], out _), Is.False);
    }

    #endregion

    #region Tools

    /// <summary>Writes a text as the content of a JSON string, with an escape wherever the grammar wants one and, by chance, where it allows one.</summary>
    private static byte[] Escaped(string text, Random random)
    {
        var raw = new StringBuilder();
        foreach (var rune in text.EnumerateRunes())
        {
            var simple = rune.Value switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\b' => "\\b",
                '\f' => "\\f",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                '/' => "\\/",
                _ => null
            };

            if (simple != null && random.Next(2) == 0)
            {
                raw.Append(simple);
            }
            else if (rune.Value < 0x20 || rune.Value is '"' or '\\' || random.Next(3) == 0)
            {
                // Every UTF-16 unit of the character as an escape: both halves of a pair, or neither.
                foreach (var unit in rune.ToString())
                    raw.Append("\\u").Append(((int)unit).ToString(random.Next(2) == 0 ? "x4" : "X4"));
            }
            else
            {
                raw.Append(rune.ToString());
            }
        }

        return Encoding.UTF8.GetBytes(raw.ToString());
    }

    #endregion
}
