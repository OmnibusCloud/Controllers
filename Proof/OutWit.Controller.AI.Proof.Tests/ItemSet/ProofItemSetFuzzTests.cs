using System.Diagnostics;
using System.Text;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.ItemSet;

/// <summary>
/// A fuzz over sets with a fixed seed: honest lines with fields dropped, doubled, renamed and given values
/// of other types, lines cut short and run together, raw bytes put in, and sets cut at limits drawn
/// anywhere. Whatever comes out is an item a node takes again or a refusal of the contract, the bytes and
/// their digest are the file's, and nothing is thrown.
/// </summary>
[TestFixture]
public sealed class ProofItemSetFuzzTests
{
    #region Constants

    private const int SEED = 20261203;
    private const int ROUNDS = 20_000;
    private const string CHALLENGE = "\"theorem foo (n : Nat) : n + 0 = n := by sorry\"";

    /// <summary>Honest lines, each as its fields: a name and a value as JSON.</summary>
    private static readonly (string Name, string Value)[][] LINES =
    [
        [("id", "\"a\""), ("challenge", CHALLENGE), ("solution", "\"by simp\"")],
        [("id", "\"b\""), ("challenge", CHALLENGE), ("solution", "\"theorem foo (n : Nat) : n + 0 = n := by simp\""), ("expected", "\"accepted\""), ("tags", "\"kit a\"")],
        [("tags", "\"\""), ("solution", "\"by omega\""), ("open", "[\"Nat\",\"scoped BigOperators\"]"), ("challenge", "\"theorem bar : True := sorry\""), ("id", "\"c\"")],
        [("id", "\"d-1\""), ("challenge", "\"/-- one -/ theorem bar : 1 = 1 := by\\n  sorry\""), ("solution", "\"by\\n  rfl\""), ("open", "[]"), ("expected", "\"not_accepted\"")]
    ];

    private static readonly string[] NAMES = ["id", "challenge", "solution", "open", "expected", "tags", "Id", "challenge_file", "ope\\u006e", "", "x"];

    private static readonly byte[] RAW = [0x00, 0x09, 0x0D, 0x0A, 0x22, 0x5C, 0x7B, 0x7D, 0x5B, 0x5D, 0x2C, 0x3A, 0x20, 0x80, 0xC0, 0xE2, 0xFF, 0x7F];

    /// <summary>The codes the mutations reach.</summary>
    private static readonly string[] REACHED =
    [
        ProofRunRefusals.ROW_MALFORMED, ProofRunRefusals.ID_INVALID, ProofRunRefusals.ID_DUPLICATE, ProofRunRefusals.FIELD_MISSING, ProofRunRefusals.FIELD_INVALID,
        ProofRunRefusals.FIELD_NOT_ALLOWED, ProofRefusalCodes.TEXT_TOO_LONG, ProofRefusalCodes.CHARACTER_NOT_ALLOWED, ProofRefusalCodes.SYNTAX_ERROR,
        ProofRefusalCodes.COMMAND_NOT_ALLOWED, ProofRefusalCodes.CHALLENGE_INVALID, ProofRefusalCodes.NAME_MISMATCH, ProofRefusalCodes.DECLARATION_COUNT, ProofRunRefusals.TOO_MANY_ITEMS,
        ProofRunRefusals.SET_TOO_LARGE
    ];

    #endregion

    #region Fuzz Tests

    [Test]
    public void AMutatedSetIsItemsAndRefusalsOfTheContractTest()
    {
        var random = new Random(SEED);
        var values = Values();
        var codes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var (accepted, rows) = (0, 0);
        var watch = Stopwatch.StartNew();

        for (var round = 0; round < ROUNDS; round++)
        {
            var set = Set(random, values);
            var maxBytes = random.Next(8) == 0 ? random.Next(1, set.Length + 10) : ProofInputLimits.ITEM_SET_BYTES;
            var maxItems = random.Next(8) == 0 ? random.Next(0, 4) : ProofInputLimits.ITEMS;

            foreach (var row in ProofItemSets.Read(set, maxBytes, maxItems).Rows)
            {
                rows++;
                if (row.IsAccepted)
                    accepted++;
                else
                    codes[row.Refusal.Code] = codes.GetValueOrDefault(row.Refusal.Code) + 1;
            }
        }

        watch.Stop();
        TestContext.Out.WriteLine($"{ROUNDS} sets, {rows} rows in {watch.ElapsedMilliseconds} ms: {accepted} items, {rows - accepted} refusals");
        foreach (var (code, count) in codes)
            TestContext.Out.WriteLine($"  {code}: {count}");

        // The fuzz is worth its name only while it reaches both outcomes, and every code of a row it can make.
        Assert.That(accepted, Is.GreaterThan(rows / 10));
        Assert.That(rows - accepted, Is.GreaterThan(rows / 3));
        Assert.That(codes.Keys, Is.SupersetOf(REACHED));
    }

    [Test]
    public void BytesThatAreNoSetAtAllAreRefusalsTest()
    {
        var random = new Random(SEED + 1);
        for (var round = 0; round < 2_000; round++)
        {
            var bytes = new byte[random.Next(400)];
            random.NextBytes(bytes);
            foreach (var row in ProofItemSets.Read(bytes).Rows)
                Assert.That(row.Refusal?.Code, Is.EqualTo(ProofRunRefusals.ROW_MALFORMED));
        }
    }

    #endregion

    #region Tools

    /// <summary>One to four lines, each an honest line changed up to three times.</summary>
    private static byte[] Set(Random random, string[] values)
    {
        var bytes = new List<byte>();
        if (random.Next(20) == 0)
            bytes.AddRange([0xEF, 0xBB, 0xBF]);

        var lines = 1 + random.Next(4);
        for (var line = 0; line < lines; line++)
        {
            var fields = LINES[random.Next(LINES.Length)].ToList();
            var changes = random.Next(4);
            for (var change = 0; change < changes; change++)
                Change(fields, random, values);

            var text = Encoding.UTF8.GetBytes("{" + string.Join(",", fields.Select(field => $"\"{field.Name}\":{field.Value}")) + "}").ToList();
            if (random.Next(6) == 0)
                Damage(text, random);

            bytes.AddRange(text);

            // Most lines end as lines do; some run into the next, some have a blank line behind them.
            bytes.AddRange(random.Next(12) switch
            {
                0 => [],
                1 or 2 => "\r\n"u8.ToArray(),
                3 => "\n \t\n"u8.ToArray(),
                _ => "\n"u8.ToArray()
            });
        }

        return bytes.ToArray();
    }

    private static void Change(List<(string Name, string Value)> fields, Random random, string[] values)
    {
        if (fields.Count == 0)
        {
            fields.Add((NAMES[random.Next(NAMES.Length)], values[random.Next(values.Length)]));
            return;
        }

        var at = random.Next(fields.Count);
        switch (random.Next(6))
        {
            case 0:
                fields.RemoveAt(at);
                break;
            case 1:
                fields.Insert(random.Next(fields.Count + 1), fields[at]);
                break;
            case 2:
                fields[at] = (fields[at].Name, values[random.Next(values.Length)]);
                break;
            case 3:
                fields[at] = (NAMES[random.Next(NAMES.Length)], fields[at].Value);
                break;
            case 4:
                fields.Insert(at, (NAMES[random.Next(NAMES.Length)], values[random.Next(values.Length)]));
                break;
            default:
                var other = random.Next(fields.Count);
                (fields[at], fields[other]) = (fields[other], fields[at]);
                break;
        }
    }

    /// <summary>A line cut short, or with raw bytes put in or over its own.</summary>
    private static void Damage(List<byte> line, Random random)
    {
        switch (random.Next(3))
        {
            case 0:
                var kept = random.Next(line.Count);
                line.RemoveRange(kept, line.Count - kept);
                break;
            case 1:
                line.Insert(random.Next(line.Count + 1), RAW[random.Next(RAW.Length)]);
                break;
            default:
                line[random.Next(line.Count)] = RAW[random.Next(RAW.Length)];
                break;
        }
    }

    /// <summary>
    /// Values of every JSON type, and of every kind a field takes or refuses: words of the label, entries
    /// good and bad, challenges and solutions good and bad, texts with escapes that are no text, texts at
    /// and past a size.
    /// </summary>
    private static string[] Values()
    {
        return
        [
            "null", "true", "false", "0", "1.5", "1e400", "{}", "[]", "[1]", "[null]", "{\"id\":\"n\"}", "[[\"Nat\"]]",
            "\"\"", "\"a\"", "\"b\"", "\"c\"", "\"a b\"", "\"A._-9\"", "\"accepted\"", "\"not_accepted\"", "\"none\"",
            "[\"Nat\"]", "[\"Nat Real\",\"Nat (gcd lcm)\"]", "[\"Nat hiding add\"]", "[\"Nat in\"]", "[\"\"]", "[\"Nat\\nReal\"]", "[\"Nat\",5]", "[\"\\udd38\"]",
            $"[{string.Join(",", Enumerable.Repeat("\"Nat\"", 17))}]", $"[\"{new string('n', 1_025)}\"]",
            CHALLENGE, "\"theorem bar : True := sorry\"", "\"theorem bar : True := trivial\"", "\"def bar := 1\"", "\"@[simp] theorem bar : True := sorry\"",
            "\"by simp\"", "\"by\\n  #eval 1\"", "\"lemma bar : True := trivial\"", "\"theorem foo (n : Nat) : n + 0 = n := rfl theorem foo2 : True := trivial\"", "\"by\\tsimp\"", "\"/- open\"",
            "\"\\ud83d\"", "\"by\\u0000simp\"", "\"\\u0062\\u0079 simp\"", "\"" + new string('t', 300) + "\"", "\"" + new string('i', 70) + "\"", "\"" + new string('c', 16_385) + "\"",
            "\"-- " + string.Concat(Enumerable.Repeat("\\u03b1", 40_000)) + "\""
        ];
    }

    #endregion
}
