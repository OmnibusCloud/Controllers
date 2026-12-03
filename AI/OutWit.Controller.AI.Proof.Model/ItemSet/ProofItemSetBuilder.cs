using System.Globalization;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Keys;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Model.ItemSet;

/// <summary>
/// Makes a row of what a line holds: the item, its texts held to the language layer and its challenge
/// key made, or the one refusal. Which fault of several a row is refused for is the order
/// <see cref="ProofItemSetReader"/> states: of the line, of the id, of the fields, then of the texts.
/// </summary>
internal sealed class ProofItemSetBuilder
{
    #region Constants

    private const string CHALLENGE = "challenge";
    private const string SOLUTION = "solution";
    private const ProofItemSetField NEEDED = ProofItemSetField.Id | ProofItemSetField.Challenge | ProofItemSetField.Solution;

    private const string MALFORMED = "The line is not one JSON object of valid UTF-8.";
    private const string TWICE = "The item gives the field '{0}' twice.";
    private const string TOO_LONG = "The line has more than the {0:N0} bytes a line may have.";
    private const string ID = "An id is a string of 1 to {0} characters, each a letter A-Z or a-z, a digit, or one of . _ -";
    private const string DUPLICATE = "An earlier item has this id, on line {0}.";
    private const string MISSING = "The item has no field '{0}', which every item needs.";
    private const string UNKNOWN = "An item has the fields id, challenge, solution, open, expected and tags, and no other.";
    private const string OPEN = "'open' must be an array of at most {0} strings.";
    private const string EXPECTED = "'expected' must be \"accepted\" or \"not_accepted\"; an item without a label leaves the field out.";
    private const string TAGS = "'tags' must be a string of at most {0} characters of valid Unicode.";
    private const string STRING = "'{0}' must be a string.";
    private const string ENTRY = "open[{0}]: {1}";
    private const string TOO_MANY = "A set has at most {0:N0} items; this one and what follows it were not read.";
    private const string TOO_LARGE = "A set has at most {0:N0} bytes; this line and what follows it were not read.";

    #endregion

    #region Fields

    private readonly ProofItemSetIds m_ids = new();
    private readonly string m_profileManifestSha256;

    #endregion

    #region Constructors

    /// <summary>
    /// Creates a builder for the rows of one set.
    /// </summary>
    /// <param name="profileManifestSha256">The SHA-256 of the profile's environment manifest, which the challenge keys are made with.</param>
    public ProofItemSetBuilder(string profileManifestSha256)
    {
        m_profileManifestSha256 = profileManifestSha256;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Makes a row of a line that was read.
    /// </summary>
    /// <param name="line">The line's bytes.</param>
    /// <param name="number">The line's number, from 1.</param>
    /// <param name="index">The row's place among the rows, from 0.</param>
    /// <returns>The row.</returns>
    public ProofItemSetRow Build(ReadOnlySpan<byte> line, int number, int index)
    {
        var draft = ProofItemSetParser.Parse(line);

        // A row has its id, its label and its tags as far as they read, whatever else is wrong with it:
        // they go through to its result. And it takes its id: the item after it with the same one is the
        // duplicate, also when this one is refused.
        var expected = draft.Reads(ProofItemSetField.Expected) ? draft.Expected : ProofRunWords.NONE;
        var tags = draft.Reads(ProofItemSetField.Tags) ? draft.Tags : "";
        var id = draft.Reads(ProofItemSetField.Id) ? draft.Id! : "";
        var earlier = 0;
        if (id.Length > 0)
            m_ids.TryTake(id, number, out earlier);

        var item = new ProofItemData { Index = index, Id = id, Expected = expected, Tags = tags };
        var refusal = OfLine(draft, earlier) ?? OfTexts(line, draft, item);
        if (refusal == null)
            return new ProofItemSetRow(number, item, ProofKeys.Challenge(m_profileManifestSha256, ProofLangAssembler.VERSION, item.Challenge, item.Open, ProofLangHeader.CHALLENGE_MAX_HEARTBEATS));

        refusal.Row = number;
        refusal.Id = id;
        return new ProofItemSetRow(number, index, refusal, expected, tags);
    }

    /// <summary>Makes the row of a line that is longer than a line may be.</summary>
    /// <param name="number">The line's number.</param>
    /// <param name="index">The row's place.</param>
    /// <returns>The refused row.</returns>
    public static ProofItemSetRow TooLong(int number, int index)
    {
        return Cut(number, index, ProofRunRefusals.ROW_TOO_LONG, TOO_LONG, ProofInputLimits.ITEM_LINE_BYTES);
    }

    /// <summary>Makes the row of the item behind the last one a set may have.</summary>
    /// <param name="number">The line's number.</param>
    /// <param name="index">The row's place.</param>
    /// <param name="items">The most items of the set.</param>
    /// <returns>The refused row, the set's last.</returns>
    public static ProofItemSetRow TooMany(int number, int index, int items)
    {
        return Cut(number, index, ProofRunRefusals.TOO_MANY_ITEMS, TOO_MANY, items);
    }

    /// <summary>Makes the row of the line at which the set passes its size.</summary>
    /// <param name="number">The line's number.</param>
    /// <param name="index">The row's place.</param>
    /// <param name="bytes">The most bytes of the set.</param>
    /// <returns>The refused row, the set's last.</returns>
    public static ProofItemSetRow TooLarge(int number, int index, long bytes)
    {
        return Cut(number, index, ProofRunRefusals.SET_TOO_LARGE, TOO_LARGE, bytes);
    }

    #endregion

    #region Tools

    /// <summary>What is wrong with the line, its id or its fields; null when the texts can be read.</summary>
    private static ProofRefusalData? OfLine(ProofItemSetDraft draft, int earlier)
    {
        if (draft.IsMalformed)
            return Refusal(ProofRunRefusals.ROW_MALFORMED, "", MALFORMED);

        if (draft.Twice != ProofItemSetField.None)
        {
            var name = ProofItemSetParser.FirstOf(draft.Twice);
            return Refusal(ProofRunRefusals.ROW_MALFORMED, name, TWICE, name);
        }

        if ((draft.Invalid & ProofItemSetField.Id) != 0)
            return Refusal(ProofRunRefusals.ID_INVALID, ProofExportText.Token(draft.Id ?? ""), ID, ProofInputLimits.ID_CHARACTERS);

        if (earlier > 0)
            return Refusal(ProofRunRefusals.ID_DUPLICATE, "", DUPLICATE, earlier);

        var missing = NEEDED & ~draft.Seen;
        if (missing != ProofItemSetField.None)
        {
            var name = ProofItemSetParser.FirstOf(missing);
            return Refusal(ProofRunRefusals.FIELD_MISSING, name, MISSING, name);
        }

        if (draft.Invalid != ProofItemSetField.None)
            return Invalid(draft.Invalid);

        return draft.Unknown == null ? null : Refusal(ProofRunRefusals.FIELD_NOT_ALLOWED, draft.Unknown, UNKNOWN);
    }

    private static ProofRefusalData Invalid(ProofItemSetField fields)
    {
        var name = ProofItemSetParser.FirstOf(fields);
        if ((fields & (ProofItemSetField.Challenge | ProofItemSetField.Solution)) != 0)
            return Refusal(ProofRunRefusals.FIELD_INVALID, name, STRING, name);

        if ((fields & ProofItemSetField.Open) != 0)
            return Refusal(ProofRunRefusals.FIELD_INVALID, name, OPEN, ProofInputLimits.OPEN_ENTRIES);

        return (fields & ProofItemSetField.Expected) != 0
            ? Refusal(ProofRunRefusals.FIELD_INVALID, name, EXPECTED)
            : Refusal(ProofRunRefusals.FIELD_INVALID, name, TAGS, ProofInputLimits.TAGS_CHARACTERS);
    }

    /// <summary>
    /// Holds the texts to the language layer, in the order a node reads them again: the challenge, the
    /// solution against it, the namespaces in their order. What the layer took becomes the item's.
    /// </summary>
    /// <returns>The layer's refusal; null when the item is whole.</returns>
    private static ProofRefusalData? OfTexts(ReadOnlySpan<byte> line, ProofItemSetDraft draft, ProofItemData item)
    {
        var challenge = ProofLangSanitizer.Challenge(ProofItemSetText.Lean(draft.Challenge.Of(line), ProofLangLimits.CHALLENGE_BYTES));
        if (!challenge.IsAccepted)
            return OfField(challenge.Refusal, CHALLENGE);

        var solution = ProofLangSanitizer.Solution(challenge.Value, ProofItemSetText.Lean(draft.Solution.Of(line), ProofLangLimits.SOLUTION_BYTES));
        if (!solution.IsAccepted)
            return OfField(solution.Refusal, SOLUTION);

        var entries = new List<string>(draft.Open.Count);
        foreach (var place in draft.Open)
        {
            var open = ProofLangSanitizer.Open(ProofItemSetText.Lean(place.Of(line), ProofLangLimits.OPEN_BYTES));
            if (!open.IsAccepted)
            {
                // An entry is neither of an item's two texts: the sentence says which entry it is.
                open.Refusal.Reason = string.Format(CultureInfo.InvariantCulture, ENTRY, entries.Count, open.Refusal.Reason);
                return open.Refusal;
            }

            entries.Add(open.Value.Text);
        }

        item.Challenge = challenge.Value.Text;
        item.Solution = solution.Value.Text;
        item.Open = entries;
        return null;
    }

    private static ProofRefusalData OfField(ProofRefusalData refusal, string field)
    {
        refusal.Field = field;
        return refusal;
    }

    private static ProofItemSetRow Cut(int number, int index, string code, string reason, long most)
    {
        var refusal = Refusal(code, "", reason, most);
        refusal.Row = number;
        return new ProofItemSetRow(number, index, refusal);
    }

    private static ProofRefusalData Refusal(string code, string construct, string reason, params object[] arguments)
    {
        return new ProofRefusalData { Code = code, Construct = construct, Reason = string.Format(CultureInfo.InvariantCulture, reason, arguments) };
    }

    #endregion
}
