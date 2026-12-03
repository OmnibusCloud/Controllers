using System.Text;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofItemSets;

namespace OutWit.Controller.AI.Proof.Tests.ItemSet;

/// <summary>
/// What one line of an item set becomes: every code of a row with the line it refuses and an honest
/// neighbour that is taken, and an item field by field.
/// </summary>
[TestFixture]
public sealed class ProofItemSetRowTests
{
    #region Item Tests

    [Test]
    public void AnItemHasEveryFieldAsTheSetGaveItTest()
    {
        var real = "theorem foo (x : " + (char)0x211D + ") : x = x := sorry";
        var row = Accept($"{{\"tags\":\"kit/a, b\",\"open\":[\"Nat  Real\",\"scoped BigOperators\",\"Nat (gcd  lcm)\"],\"solution\":\"by\\n  rfl\",\"expected\":\"accepted\",\"id\":\"A-1._z\",\"challenge\":{Json(real)}}}");

        Assert.Multiple(() =>
        {
            Assert.That(row.Item!.Is(new ProofItemData
            {
                Index = 0,
                Id = "A-1._z",
                Challenge = real,
                Solution = "by\n  rfl",
                Open = ["Nat Real", "scoped BigOperators", "Nat (gcd lcm)"],
                Expected = ProofResultWords.ACCEPTED,
                Tags = "kit/a, b"
            }), Is.True, "the entries of open as the assembler writes them, all else byte for byte");
            Assert.That(row.Line, Is.EqualTo(1));
        });
    }

    [Test]
    public void AnItemNeedsNoMoreThanItsIdAndItsTwoTextsTest()
    {
        var item = Accept(Line()).Item!;

        Assert.Multiple(() =>
        {
            Assert.That(item.Open, Is.Empty);
            Assert.That(item.Expected, Is.EqualTo(ProofRunWords.NONE));
            Assert.That(item.Tags, Is.Empty);
        });
    }

    [Test]
    public void ItemsOfOneChallengeHaveOneKeyWhateverElseTheyGiveTest()
    {
        var (rows, _) = Read(string.Join('\n',
            Line("a", ",\"open\":[\"Nat Real\"]"),
            Line("b", ",\"open\":[\"Nat   Real\"],\"tags\":\"t\",\"expected\":\"not_accepted\"", solution: "by omega"),
            Line("c", ",\"open\":[\"Nat\",\"Real\"]"),
            Line("d"),
            Line("e", ",\"open\":[]")));

        Assert.Multiple(() =>
        {
            Assert.That(rows[1].Key, Is.EqualTo(rows[0].Key), "the entry the sanitizer writes is the same");
            Assert.That(rows[2].Key, Is.Not.EqualTo(rows[0].Key), "two entries are not one");
            Assert.That(rows[3].Key, Is.Not.EqualTo(rows[0].Key), "other open entries, another key");
            Assert.That(rows[4].Key, Is.EqualTo(rows[3].Key), "an empty list is no list");
        });
    }

    [Test]
    public void AnEscapedLineIsTheSameItemTest()
    {
        var escaped = "{\"\\u0069d\":\"\\u0061\",\"ch\\u0061llenge\":\"theorem foo (n : Nat) \\u003a n + 0 = n := by sorry\",\"solution\":\"by\\u0020simp\",\"expected\":\"\\u0061ccepted\",\"tags\":\"\\ud835\\udd38\\/\"}";

        Assert.That(Accept(escaped).Item!.Is(Accept(Line("a", $",\"expected\":\"accepted\",\"tags\":{Json(char.ConvertFromUtf32(0x1D538) + "/")}")).Item!), Is.True);
    }

    #endregion

    #region Line Tests

    [TestCase("{")]
    [TestCase("[1]")]
    [TestCase("\"id\"")]
    [TestCase("5")]
    [TestCase("{\"id\":\"a\"")]
    [TestCase("{\"id\":\"a\",}")]
    [TestCase("{\"id\":\"a\"} {}")]
    [TestCase("{\"id\":\"a\"} x")]
    [TestCase("{'id':'a'}")]
    [TestCase("{\"id\":\"a\" /* no comment */}")]
    [TestCase("{\"id\":\"a\tb\"}")]
    [TestCase("{\"id\":\"\\x\"}")]
    [TestCase("{\"id\":\"\\u00g0\"}")]
    [TestCase("{\"other\":NaN}")]
    public void ALineThatIsNotOneObjectIsMalformedTest(string line)
    {
        var refusal = Refuse(line, ProofRunRefusals.ROW_MALFORMED);

        Assert.That((refusal.Id, refusal.Construct, refusal.Reason), Is.EqualTo(("", "", "The line is not one JSON object of valid UTF-8.")), "nothing of such a line is read, its id neither");
    }

    [Test]
    public void ALineThatIsNoUtf8IsMalformedTest()
    {
        var bytes = Encoding.UTF8.GetBytes(Line("a", ",\"tags\":\"x\""));
        Accept(Encoding.UTF8.GetString(bytes));

        bytes[^3] = 0xFF;
        Refuse(bytes, ProofRunRefusals.ROW_MALFORMED);
    }

    [Test]
    public void AFieldGivenTwiceIsMalformedTest()
    {
        var refusal = Refuse("{\"id\":\"a\",\"challenge\":\"x\",\"solution\":\"y\",\"t\\u0061gs\":\"1\",\"tags\":\"2\"}", ProofRunRefusals.ROW_MALFORMED);

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Construct, Is.EqualTo("tags"), "the same name, whatever its escapes");
            Assert.That(refusal.Reason, Is.EqualTo("The item gives the field 'tags' twice."));
            Assert.That(refusal.Id, Is.EqualTo("a"), "the id reads");
        });
    }

    [Test]
    public void AnObjectIsNotMalformedForItsDepthTest()
    {
        var deep = new string('[', 100_000) + new string(']', 100_000);

        Refuse(Line("a", $",\"more\":{deep}"), ProofRunRefusals.FIELD_NOT_ALLOWED);
        Refuse(Line("a", $",\"tags\":{deep}"), ProofRunRefusals.FIELD_INVALID);
        Refuse(Line("a", $",\"open\":[{deep}]"), ProofRunRefusals.FIELD_INVALID);
    }

    #endregion

    #region Id Tests

    [TestCase("\"\"")]
    [TestCase("\"a b\"")]
    [TestCase("\"a/b\"")]
    [TestCase("\"a:b\"")]
    [TestCase("\"a\\n\"")]
    [TestCase("\"\\u0430\"")]
    [TestCase("\"\\ud835\"")]
    [TestCase("\"12345678901234567890123456789012345678901234567890123456789012345\"")]
    [TestCase("5")]
    [TestCase("null")]
    [TestCase("[\"a\"]")]
    [TestCase("{\"id\":\"a\"}")]
    public void AValueThatIsNoIdIsRefusedTest(string id)
    {
        var refusal = Refuse($"{{\"id\":{id},\"challenge\":{Json(CHALLENGE)},\"solution\":\"by simp\"}}", ProofRunRefusals.ID_INVALID);

        Assert.That(refusal.Id, Is.Empty);
    }

    [TestCase("1")]
    [TestCase("a")]
    [TestCase("numina-04217")]
    [TestCase(".._--")]
    [TestCase("1234567890123456789012345678901234567890123456789012345678901234")]
    public void AnIdIsTakenTest(string id)
    {
        Assert.That(Accept(Line(id)).Id, Is.EqualTo(id));
    }

    [Test]
    public void TheFirstRowWithAnIdKeepsItWhateverBecomesOfItTest()
    {
        var (rows, _) = Read(string.Join('\n', Line("a", ",\"more\":1"), Line("a"), Line("b"), Line("B"), Line("b"), Line("a")));

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.Refusal?.Code ?? ""), Is.EqualTo(new[]
            {
                ProofRunRefusals.FIELD_NOT_ALLOWED, ProofRunRefusals.ID_DUPLICATE, "", "", ProofRunRefusals.ID_DUPLICATE, ProofRunRefusals.ID_DUPLICATE
            }));
            Assert.That(rows[1].Refusal!.Reason, Is.EqualTo("An earlier item has this id, on line 1."));
            Assert.That(rows[4].Refusal!.Reason, Is.EqualTo("An earlier item has this id, on line 3."));
            Assert.That(rows[5].Refusal!.Reason, Is.EqualTo("An earlier item has this id, on line 1."));
            Assert.That(rows[1].Id, Is.EqualTo("a"), "a duplicate is shown with the id it repeats");
        });
    }

    #endregion

    #region Field Tests

    [TestCase("{\"challenge\":\"x\",\"solution\":\"y\"}", "id")]
    [TestCase("{\"id\":\"a\",\"solution\":\"y\"}", "challenge")]
    [TestCase("{\"id\":\"a\",\"challenge\":\"x\"}", "solution")]
    [TestCase("{\"id\":\"a\"}", "challenge")]
    [TestCase("{}", "id")]
    public void AFieldAnItemNeedsIsMissingTest(string line, string field)
    {
        var refusal = Refuse(line, ProofRunRefusals.FIELD_MISSING);

        Assert.That((refusal.Construct, refusal.Reason), Is.EqualTo((field, $"The item has no field '{field}', which every item needs.")));
    }

    [TestCase("challenge", "5")]
    [TestCase("challenge", "null")]
    [TestCase("solution", "[\"by simp\"]")]
    [TestCase("solution", "{}")]
    public void AnItemsTextThatIsNoStringIsRefusedTest(string field, string value)
    {
        var line = field == "challenge" ? $"{{\"id\":\"a\",\"challenge\":{value},\"solution\":\"y\"}}" : $"{{\"id\":\"a\",\"challenge\":\"x\",\"solution\":{value}}}";
        var refusal = Refuse(line, ProofRunRefusals.FIELD_INVALID);

        Assert.That((refusal.Field, refusal.Construct, refusal.Reason), Is.EqualTo(("", field, $"'{field}' must be a string.")), "the refusal is about the row, not a place in a text");
    }

    [TestCase("\"Nat\"")]
    [TestCase("null")]
    [TestCase("[5]")]
    [TestCase("[\"Nat\",null]")]
    [TestCase("[[\"Nat\"]]")]
    [TestCase("{\"0\":\"Nat\"}")]
    public void AListOfNamespacesOfAnotherTypeIsRefusedTest(string open)
    {
        Assert.That(Refuse(Line("a", $",\"open\":{open}"), ProofRunRefusals.FIELD_INVALID).Reason, Is.EqualTo("'open' must be an array of at most 16 strings."));
    }

    [Test]
    public void AnItemOpensAtMostSixteenEntriesTest()
    {
        static string Open(int count)
        {
            return $",\"open\":[{string.Join(',', Enumerable.Repeat("\"Nat\"", count))}]";
        }

        Assert.That(Accept(Line("a", Open(16))).Item!.Open, Has.Count.EqualTo(16));
        Refuse(Line("a", Open(17)), ProofRunRefusals.FIELD_INVALID);
    }

    [TestCase("\"none\"")]
    [TestCase("\"Accepted\"")]
    [TestCase("\"\"")]
    [TestCase("true")]
    [TestCase("null")]
    [TestCase("\"accepted \"")]
    public void ALabelIsOneOfTwoWordsTest(string expected)
    {
        Assert.That(Refuse(Line("a", $",\"expected\":{expected}"), ProofRunRefusals.FIELD_INVALID).Construct, Is.EqualTo("expected"));
        Assert.That(Accept(Line("a", ",\"expected\":\"not_accepted\"")).Expected, Is.EqualTo(ProofRunWords.NOT_ACCEPTED));
    }

    [Test]
    public void TagsAreCountedInCharactersAndNotInUnitsTest()
    {
        var wide = char.ConvertFromUtf32(0x1D538);
        var escaped = "\\ud835\\udd38";

        Assert.Multiple(() =>
        {
            Assert.That(Accept(Line("a", $",\"tags\":{Json(string.Concat(Enumerable.Repeat(wide, 256)))}")).Tags, Has.Length.EqualTo(512), "256 characters of two units each");
            Assert.That(Accept(Line("a", $",\"tags\":\"{string.Concat(Enumerable.Repeat(escaped, 256))}\"")).Tags, Has.Length.EqualTo(512), "the same, each in twelve bytes of JSON");
            Assert.That(Accept(Line("a", ",\"tags\":\"\"")).Tags, Is.Empty);
        });
        Refuse(Line("a", $",\"tags\":{Json(string.Concat(Enumerable.Repeat(wide, 257)))}"), ProofRunRefusals.FIELD_INVALID);
        Refuse(Line("a", $",\"tags\":\"{new string('t', 257)}\""), ProofRunRefusals.FIELD_INVALID);
        Refuse(Line("a", $",\"tags\":\"{string.Concat(Enumerable.Repeat("\\u0041", 257))}\""), ProofRunRefusals.FIELD_INVALID);
        Refuse(Line("a", ",\"tags\":\"\\ud835\""), ProofRunRefusals.FIELD_INVALID);
        Refuse(Line("a", ",\"tags\":7"), ProofRunRefusals.FIELD_INVALID);
    }

    [TestCase("Id", "Id")]
    [TestCase("challenge_file", "challenge_file")]
    [TestCase("", "")]
    [TestCase("a\\u0062", "a\\u0062")]
    [TestCase("\\ud835", "\\ud835")]
    public void ANameThatIsNoFieldIsRefusedAndShownTest(string name, string shown)
    {
        var refusal = Refuse(Line("a", $",\"{name}\":[{{\"deep\":1}}]"), ProofRunRefusals.FIELD_NOT_ALLOWED);

        Assert.That((refusal.Construct, refusal.Reason), Is.EqualTo((shown, "An item has the fields id, challenge, solution, open, expected and tags, and no other.")));
    }

    [Test]
    public void ALongNameIsShownCutTest()
    {
        var refusal = Refuse(Line("a", $",\"{new string('n', 100_000)}\":1"), ProofRunRefusals.FIELD_NOT_ALLOWED);

        Assert.That(refusal.Construct, Is.EqualTo(new string('n', 61) + "..."));
    }

    #endregion

    #region Text Tests

    [Test]
    public void ATextOfTheLanguageLayerIsRefusedWithTheFieldAndThePlaceTest()
    {
        var challenge = Refuse(Line("a", challenge: "theorem foo : True := by\n  trivial"), ProofRefusalCodes.CHALLENGE_INVALID);
        var solution = Refuse(Line("b", solution: "by\n  simp\n  #eval 1"), ProofRefusalCodes.COMMAND_NOT_ALLOWED);

        Assert.Multiple(() =>
        {
            Assert.That((challenge.Field, challenge.Line, challenge.Construct), Is.EqualTo(("challenge", 2, "trivial")));
            Assert.That((solution.Field, solution.Line, solution.Construct), Is.EqualTo(("solution", 3, "#eval")));
            Assert.That(solution.Id, Is.EqualTo("b"));
        });
    }

    [Test]
    public void ARefusedEntryOfTheNamespacesIsNamedByItsPlaceTest()
    {
        var refusal = Refuse(Line("a", ",\"open\":[\"Nat\",\"Real in\"]"), ProofRefusalCodes.SYNTAX_ERROR);

        Assert.That((refusal.Field, refusal.Line), Is.EqualTo(("", 0)), "an entry is neither of the two texts");
        Assert.That(refusal.Reason, Does.StartWith("open[1]: "));
        Refuse(Line("a", ",\"open\":[\"\"]"), ProofRefusalCodes.SYNTAX_ERROR);
    }

    [TestCase("challenge")]
    [TestCase("solution")]
    public void HalfOfASurrogatePairIsACharacterATextMayNotHoldTest(string field)
    {
        var text = field == "challenge" ? CHALLENGE : SOLUTION;
        var line = Line(challenge: CHALLENGE, solution: SOLUTION).Replace(Json(text), $"\"{text}\\n-- \\ud835\"", StringComparison.Ordinal);
        var refusal = Refuse(line, ProofRefusalCodes.CHARACTER_NOT_ALLOWED);

        Assert.That((refusal.Field, refusal.Line, refusal.Construct), Is.EqualTo((field, 2, "U+D835")));
    }

    [Test]
    public void HalfOfASurrogatePairInAnEntryIsRefusedTooTest()
    {
        var refusal = Refuse(Line("a", ",\"open\":[\"Nat\\udd38\"]"), ProofRefusalCodes.CHARACTER_NOT_ALLOWED);

        Assert.That(refusal.Construct, Is.EqualTo("U+DD38"));
    }

    [TestCase(ProofLangLimits.CHALLENGE_BYTES, "challenge")]
    [TestCase(ProofLangLimits.SOLUTION_BYTES, "solution")]
    public void ATextIsHeldToItsSizeInBytesHoweverItIsWrittenTest(int most, string field)
    {
        var tail = "\n--";
        string Of(string text)
        {
            return field == "challenge" ? Line(challenge: CHALLENGE + text) : Line(solution: SOLUTION + text);
        }

        var room = most - (field == "challenge" ? CHALLENGE : SOLUTION).Length - tail.Length;
        Accept(Of(tail + new string('x', room)));
        Assert.That(Refuse(Of(tail + new string('x', room + 1)), ProofRefusalCodes.TEXT_TOO_LONG).Field, Is.EqualTo(field));

        // The letter of two bytes, written as itself and as an escape of six: half as many of them.
        var alpha = ((char)0x3B1).ToString();
        Accept(Of(tail + string.Concat(Enumerable.Repeat(alpha, room / 2))));
        Accept(Of(tail + string.Concat(Enumerable.Repeat(alpha, room / 2))).Replace("\\u03B1", alpha, StringComparison.Ordinal));
        Refuse(Of(tail + string.Concat(Enumerable.Repeat(alpha, room / 2 + 1))), ProofRefusalCodes.TEXT_TOO_LONG);

        // A megabyte of escapes, and of one long text: refused without being made whole.
        Refuse(Of(tail + new string((char)0x3B1, 1_000_000)), ProofRefusalCodes.TEXT_TOO_LONG);
        Refuse(Of(tail + string.Concat(Enumerable.Repeat(char.ConvertFromUtf32(0x1D538), 100_000))).Replace("\\uD835\\uDD38", char.ConvertFromUtf32(0x1D538), StringComparison.Ordinal), ProofRefusalCodes.TEXT_TOO_LONG);
    }

    [Test]
    public void AnEntryIsHeldToItsSizeTest()
    {
        static string Open(int length)
        {
            return $",\"open\":[\"{string.Join(' ', Enumerable.Repeat("Nat", length))}\"]";
        }

        Accept(Line("a", Open(256)));
        Assert.That(Refuse(Line("a", Open(257)), ProofRefusalCodes.TEXT_TOO_LONG).Reason, Does.StartWith("open[0]: "));
    }

    #endregion
}
