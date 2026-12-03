using System.Text.Json;
using System.Text.Unicode;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Model.ItemSet;

/// <summary>
/// Reads one line of an item set into its fields, strictly: a field is taken exactly when the published
/// schema of an item allows its value, as far as a single field goes (the Lean texts are the language
/// layer's). The whole line is always read, so what is wrong with it does not depend on the order of its
/// members. Nothing is thrown for what a line holds, and nothing of a line is copied but its id, its
/// tags and one name that is no field.
/// </summary>
internal static class ProofItemSetParser
{
    #region Constants

    /// <summary>
    /// An object may be nested as deep as its line is long: the reader of JSON keeps one bit a level and
    /// walks without recursion, and "not one JSON object" stays the only thing a malformed line is.
    /// </summary>
    private static readonly JsonReaderOptions READER_OPTIONS = new() { MaxDepth = ProofInputLimits.ITEM_LINE_BYTES, CommentHandling = JsonCommentHandling.Disallow, AllowTrailingCommas = false };

    private static readonly (string Name, byte[] Bytes, ProofItemSetField Field)[] FIELDS =
    [
        ("id", "id"u8.ToArray(), ProofItemSetField.Id),
        ("challenge", "challenge"u8.ToArray(), ProofItemSetField.Challenge),
        ("solution", "solution"u8.ToArray(), ProofItemSetField.Solution),
        ("open", "open"u8.ToArray(), ProofItemSetField.Open),
        ("expected", "expected"u8.ToArray(), ProofItemSetField.Expected),
        ("tags", "tags"u8.ToArray(), ProofItemSetField.Tags)
    ];

    #endregion

    #region Functions

    /// <summary>
    /// Reads the fields of one line.
    /// </summary>
    /// <param name="line">The line's bytes, without its line end.</param>
    /// <returns>What the line holds.</returns>
    public static ProofItemSetDraft Parse(ReadOnlySpan<byte> line)
    {
        if (!Utf8.IsValid(line))
            return new ProofItemSetDraft { IsMalformed = true };

        var draft = new ProofItemSetDraft();
        var reader = new Utf8JsonReader(line, READER_OPTIONS);

        try
        {
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
                return new ProofItemSetDraft { IsMalformed = true };

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var field = FieldOf(reader.ValueSpan);
                if (field == ProofItemSetField.None)
                    draft.Unknown ??= ProofExportText.Token(reader.ValueSpan);

                reader.Read();
                if (field == ProofItemSetField.None || draft.Has(field))
                {
                    draft.Twice |= field;
                    reader.Skip();
                    continue;
                }

                draft.Seen |= field;
                if (!ReadValue(ref reader, draft, field))
                    draft.Invalid |= field;
            }

            // Anything behind the object is the reader's own error.
            reader.Read();
        }
        catch (JsonException)
        {
            return new ProofItemSetDraft { IsMalformed = true };
        }

        return draft;
    }

    /// <summary>The first of some fields in the order of the contract.</summary>
    /// <param name="fields">The fields.</param>
    /// <returns>The field's name; empty when there are none.</returns>
    public static string FirstOf(ProofItemSetField fields)
    {
        foreach (var (name, _, field) in FIELDS)
        {
            if ((fields & field) != 0)
                return name;
        }

        return "";
    }

    #endregion

    #region Tools

    private static ProofItemSetField FieldOf(ReadOnlySpan<byte> raw)
    {
        foreach (var (_, bytes, field) in FIELDS)
        {
            if (ProofItemSetText.Is(raw, bytes))
                return field;
        }

        return ProofItemSetField.None;
    }

    /// <summary>Reads a field's value to its end, whatever it is.</summary>
    /// <returns>False when the field does not take it.</returns>
    private static bool ReadValue(ref Utf8JsonReader reader, ProofItemSetDraft draft, ProofItemSetField field)
    {
        if (field == ProofItemSetField.Open)
            return ReadOpen(ref reader, draft);

        if (reader.TokenType != JsonTokenType.String)
        {
            reader.Skip();
            return false;
        }

        var raw = reader.ValueSpan;
        switch (field)
        {
            case ProofItemSetField.Id:
                draft.Id = ProofItemSetText.Short(raw, ProofInputLimits.ID_CHARACTERS);
                return draft.Id != null && ProofItemSetIds.IsId(draft.Id);
            case ProofItemSetField.Challenge:
                draft.Challenge = PlaceOf(ref reader);
                return true;
            case ProofItemSetField.Solution:
                draft.Solution = PlaceOf(ref reader);
                return true;
            case ProofItemSetField.Expected:
                draft.Expected = ProofItemSetText.Is(raw, "accepted"u8) ? ProofResultWords.ACCEPTED : ProofItemSetText.Is(raw, "not_accepted"u8) ? ProofRunWords.NOT_ACCEPTED : ProofRunWords.NONE;
                return draft.Expected != ProofRunWords.NONE;
            default:
                var tags = ProofItemSetText.Short(raw, ProofInputLimits.TAGS_CHARACTERS);
                draft.Tags = tags ?? "";
                return tags != null;
        }
    }

    /// <summary>The entries of the namespaces: an array of at most so many strings, which may be empty.</summary>
    private static bool ReadOpen(ref Utf8JsonReader reader, ProofItemSetDraft draft)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            reader.Skip();
            return false;
        }

        var entries = new List<ProofItemSetPlace>();
        var reads = true;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            // Past the bound, or behind a wrong entry, nothing is kept: the array is only passed to its end.
            reads = reads && reader.TokenType == JsonTokenType.String && entries.Count < ProofInputLimits.OPEN_ENTRIES;
            if (reads)
                entries.Add(PlaceOf(ref reader));
            else
                reader.Skip();
        }

        draft.Open = entries;
        return reads;
    }

    private static ProofItemSetPlace PlaceOf(ref Utf8JsonReader reader)
    {
        return new ProofItemSetPlace((int)reader.TokenStartIndex + 1, reader.ValueSpan.Length);
    }

    #endregion
}
