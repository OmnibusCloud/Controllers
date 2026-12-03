using System.Text;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.ItemSet;

/// <summary>
/// The fixed order of the refusals: every fault a row can have, put into one line with every fault behind
/// it, one by one and all together, and the members of the line in one order and in the other. The row is
/// refused for the earlier fault each time.
/// </summary>
[TestFixture]
public sealed class ProofItemSetOrderTests
{
    #region Constants

    private const string BEFORE = "the line before";

    /// <summary>The faults of a row in their order: a name, the code, the field the refusal names, and what makes the fault.</summary>
    private static readonly (string Name, string Code, string Construct, Action<List<(string Name, string Value)>> Make)[] FAULTS =
    [
        ("not one object", ProofRunRefusals.ROW_MALFORMED, "", fields => fields.Add(("raw", "}"))),
        ("a field twice", ProofRunRefusals.ROW_MALFORMED, "expected", fields => fields.Add(("expected", "\"accepted\""))),
        ("no id", ProofRunRefusals.ID_INVALID, "a b", fields => Set(fields, "id", "\"a b\"")),
        ("an earlier item's id", ProofRunRefusals.ID_DUPLICATE, "", fields => fields.Insert(0, (BEFORE, ""))),
        ("a field missing", ProofRunRefusals.FIELD_MISSING, "solution", fields => fields.RemoveAll(field => field.Name == "solution")),
        ("a list that is none", ProofRunRefusals.FIELD_INVALID, "open", fields => Set(fields, "open", "5")),
        ("a label that is none", ProofRunRefusals.FIELD_INVALID, "expected", fields => Set(fields, "expected", "\"maybe\"")),
        ("tags that are none", ProofRunRefusals.FIELD_INVALID, "tags", fields => Set(fields, "tags", "5")),
        ("a name that is no field", ProofRunRefusals.FIELD_NOT_ALLOWED, "more", fields => fields.Add(("more", "1"))),
        ("a challenge refused", ProofRefusalCodes.CHALLENGE_INVALID, "trivial", fields => Set(fields, "challenge", "\"theorem foo : True := trivial\"")),
        ("a solution refused", ProofRefusalCodes.COMMAND_NOT_ALLOWED, "#eval", fields => Set(fields, "solution", "\"by simp\\n#eval 1\"")),
        ("an entry refused", ProofRefusalCodes.SYNTAX_ERROR, "in", fields => Set(fields, "open", "[\"Real in\"]"))
    ];

    #endregion

    #region Sources

    private static IEnumerable<TestCaseData> Faults()
    {
        return Enumerable.Range(0, FAULTS.Length).Select(at => new TestCaseData(at).SetName($"{{m}}({FAULTS[at].Name})"));
    }

    #endregion

    #region Order Tests

    [TestCaseSource(nameof(Faults))]
    public void ARowIsRefusedForTheEarlierOfTwoFaultsTest(int first)
    {
        Assert.Multiple(() =>
        {
            for (var second = first; second < FAULTS.Length; second++)
                Hold(first, [second]);

            Hold(first, [.. Enumerable.Range(first, FAULTS.Length - first)]);
        });
    }

    [Test]
    public void TheLineIsHeldToItsLengthBeforeAnythingOfItIsReadTest()
    {
        var padding = new string(' ', ProofInputLimits.ITEM_LINE_BYTES);

        Assert.Multiple(() =>
        {
            Assert.That(ProofItemSets.Refuse(padding + "{", ProofRunRefusals.ROW_TOO_LONG).Id, Is.Empty);
            Assert.That(ProofItemSets.Refuse(Line([], false) + padding, ProofRunRefusals.ROW_TOO_LONG).Id, Is.Empty);
        });
    }

    [Test]
    public void TheSetsOwnLimitsComeBeforeTheRowsFaultsTest()
    {
        var line = ProofItemSets.Line("a");
        var set = $"{line}\n{line}\n{line}\n";
        var tooLong = $"{line}\n{new string(' ', ProofInputLimits.ITEM_LINE_BYTES)}{{\n{line}\n";

        Assert.Multiple(() =>
        {
            // The second line has the first one's id, is malformed, or is too long: the set's limit is what it is refused for.
            Assert.That(Codes(set, maxItems: 1), Is.EqualTo(new[] { "", ProofRunRefusals.TOO_MANY_ITEMS }));
            Assert.That(Codes($"{line}\n{{\n{line}\n", maxItems: 1), Is.EqualTo(new[] { "", ProofRunRefusals.TOO_MANY_ITEMS }));
            Assert.That(Codes(tooLong, maxItems: 1), Is.EqualTo(new[] { "", ProofRunRefusals.TOO_MANY_ITEMS }));
            Assert.That(Codes(set, maxBytes: line.Length + 5), Is.EqualTo(new[] { "", ProofRunRefusals.SET_TOO_LARGE }));
            Assert.That(Codes(tooLong, maxBytes: ProofInputLimits.ITEM_LINE_BYTES), Is.EqualTo(new[] { "", ProofRunRefusals.SET_TOO_LARGE }));
            Assert.That(Codes(tooLong, maxBytes: ProofInputLimits.ITEM_LINE_BYTES + line.Length + 2), Is.EqualTo(new[] { "", ProofRunRefusals.SET_TOO_LARGE }), "inside the line, behind what a line may have");

            // Both at one line: the size.
            Assert.That(Codes(set, maxBytes: line.Length + 5, maxItems: 1), Is.EqualTo(new[] { "", ProofRunRefusals.SET_TOO_LARGE }));
        });
    }

    #endregion

    #region Tools

    private static void Hold(int first, int[] others)
    {
        var fields = Fields();

        // The faults are made from the last to the first, so that of two that change one field the earlier one stands.
        foreach (var at in others.Append(first).Distinct().OrderDescending())
            FAULTS[at].Make(fields);

        foreach (var reversed in new[] { false, true })
        {
            var before = fields.Any(field => field.Name == BEFORE) ? ProofItemSets.Line("a") + "\n" : "";
            var line = Line([.. fields.Where(field => field.Name != BEFORE)], reversed);
            var (code, construct, _, _, _) = Answer(before + line);
            Assert.That((code, construct), Is.EqualTo((FAULTS[first].Code, FAULTS[first].Construct)), $"{FAULTS[first].Name} with {string.Join(", ", others.Select(at => FAULTS[at].Name))}: {line}");
        }
    }

    private static (string Code, string Construct, string Field, int Line, string Reason) Answer(string set)
    {
        var refusal = ProofItemSets.Read(set).Rows[^1].Refusal;
        return (refusal?.Code ?? "", refusal?.Construct ?? "", refusal?.Field ?? "", refusal?.Line ?? 0, refusal?.Reason ?? "");
    }

    private static string[] Codes(string set, long maxBytes = ProofInputLimits.ITEM_SET_BYTES, int maxItems = ProofInputLimits.ITEMS)
    {
        return [.. ProofItemSets.Read(Encoding.UTF8.GetBytes(set), maxBytes, maxItems).Rows.Select(row => row.Refusal?.Code ?? "")];
    }

    private static List<(string Name, string Value)> Fields()
    {
        return
        [
            ("id", "\"a\""), ("challenge", ProofItemSets.Json(ProofItemSets.CHALLENGE)), ("solution", ProofItemSets.Json(ProofItemSets.SOLUTION)), ("open", "[\"Nat\"]"),
            ("expected", "\"accepted\""), ("tags", "\"t\"")
        ];
    }

    private static void Set(List<(string Name, string Value)> fields, string name, string value)
    {
        for (var at = 0; at < fields.Count; at++)
        {
            if (fields[at].Name == name)
                fields[at] = (name, value);
        }
    }

    private static string Line(List<(string Name, string Value)> fields, bool reversed)
    {
        var members = (fields.Count == 0 ? Fields() : fields).Where(field => field.Name != "raw").Select(field => $"\"{field.Name}\":{field.Value}");
        return "{" + string.Join(',', reversed ? members.Reverse() : members) + "}" + string.Concat(fields.Where(field => field.Name == "raw").Select(field => field.Value));
    }

    #endregion
}
