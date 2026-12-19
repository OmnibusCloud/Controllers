using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Model.Keys;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Item sets as the tests make and read them, and what holds of every row whatever the line was: it is an
/// item with its key or a refusal, never both; a refusal has a code of the contract, the row's line, one
/// short sentence and no more of the line than 64 characters; an item is what a node takes again.
/// </summary>
internal static class ProofItemSets
{
    #region Constants

    /// <summary>A digest that stands for a profile's manifest.</summary>
    public const string PROFILE = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    /// <summary>The challenge of the items whose point is not the challenge.</summary>
    public const string CHALLENGE = ProofLangRuns.CHALLENGE;

    /// <summary>A solution of that challenge.</summary>
    public const string SOLUTION = "by simp";

    /// <summary>The longest sentence of a refusal: one of the language layer's with the entry it is about.</summary>
    public const int REASON_CHARACTERS = ProofLangRuns.REASON_CHARACTERS + 16;

    #endregion

    #region Functions

    /// <summary>The line of an item.</summary>
    /// <param name="id">The id.</param>
    /// <param name="more">Fields behind the id, the challenge and the solution, as JSON, each with its comma before it.</param>
    /// <param name="challenge">The challenge.</param>
    /// <param name="solution">The solution.</param>
    /// <returns>The line, without a line end.</returns>
    public static string Line(string id = "a", string more = "", string challenge = CHALLENGE, string solution = SOLUTION)
    {
        return $"{{\"id\":{Json(id)},\"challenge\":{Json(challenge)},\"solution\":{Json(solution)}{more}}}";
    }

    /// <summary>A text as JSON.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The JSON string with its quotes.</returns>
    public static string Json(string text)
    {
        return JsonSerializer.Serialize(text);
    }

    /// <summary>Reads a set to its end.</summary>
    /// <param name="set">The set.</param>
    /// <param name="maxBytes">The most bytes of the set.</param>
    /// <param name="maxItems">The most items of the set.</param>
    /// <returns>The rows and the summary.</returns>
    public static (List<ProofItemSetRow> Rows, ProofItemSetSummary Summary) Read(string set, long maxBytes = ProofInputLimits.ITEM_SET_BYTES, int maxItems = ProofInputLimits.ITEMS)
    {
        return Read(Encoding.UTF8.GetBytes(set), maxBytes, maxItems);
    }

    /// <summary>Reads a set to its end, and holds every row and the summary to what always holds.</summary>
    /// <param name="set">The set.</param>
    /// <param name="maxBytes">The most bytes of the set.</param>
    /// <param name="maxItems">The most items of the set.</param>
    /// <returns>The rows and the summary.</returns>
    public static (List<ProofItemSetRow> Rows, ProofItemSetSummary Summary) Read(byte[] set, long maxBytes = ProofInputLimits.ITEM_SET_BYTES, int maxItems = ProofInputLimits.ITEMS)
    {
        using var stream = new MemoryStream(set, writable: false);
        using var reader = new ProofItemSetReader(stream, PROFILE, maxBytes, maxItems);
        var rows = new List<ProofItemSetRow>();
        while (reader.TryRead(out var row))
        {
            Hold(row);
            rows.Add(row);
        }

        var summary = reader.Summary;
        Assert.That(reader.TryRead(out var after), Is.False, "a set that has ended stays ended");
        Assert.That(after, Is.Null);
        Hold(rows, summary, set);
        return (rows, summary);
    }

    /// <summary>Reads a set of one line that must be an item.</summary>
    /// <param name="line">The line.</param>
    /// <returns>The row.</returns>
    public static ProofItemSetRow Accept(string line)
    {
        var row = Read(line).Rows.Single();
        Assert.That(row.IsAccepted, Is.True, $"refused: {row.Refusal?.Code}: {row.Refusal?.Reason}");
        return row;
    }

    /// <summary>Reads a set of one line that must be refused with a code.</summary>
    /// <param name="line">The line.</param>
    /// <param name="code">The code.</param>
    /// <returns>The refusal.</returns>
    public static ProofRefusalData Refuse(string line, string code)
    {
        return Refuse(Encoding.UTF8.GetBytes(line), code);
    }

    /// <summary>Reads a set of one line that must be refused with a code.</summary>
    /// <param name="line">The line.</param>
    /// <param name="code">The code.</param>
    /// <returns>The refusal.</returns>
    public static ProofRefusalData Refuse(byte[] line, string code)
    {
        var row = Read(line).Rows.Single();
        Assert.That(row.IsAccepted, Is.False, "the line was taken");
        Assert.That(row.Refusal!.Code, Is.EqualTo(code), row.Refusal.Reason);
        return row.Refusal;
    }

    /// <summary>The SHA-256 of bytes, as a set is stated with it.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>64 lower-case hexadecimal digits.</returns>
    public static string Sha256(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    /// <summary>Holds a row to what every row keeps.</summary>
    /// <param name="row">The row.</param>
    public static void Hold(ProofItemSetRow row)
    {
        Assert.That(row.Line, Is.GreaterThanOrEqualTo(1));
        Assert.That(row.Index, Is.GreaterThanOrEqualTo(0).And.LessThan(row.Line), "a row stands on a line of its own");
        Assert.That(row.Id.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-') && row.Id.Length <= ProofInputLimits.ID_CHARACTERS, Is.True);
        Assert.That(ProofRunWords.EXPECTED, Does.Contain(row.Expected));
        Assert.That(row.Tags.EnumerateRunes().Count(), Is.LessThanOrEqualTo(ProofInputLimits.TAGS_CHARACTERS));

        if (row.IsAccepted)
        {
            Assert.That(row.Refusal, Is.Null);
            HoldItem(row);
            return;
        }

        var refusal = row.Refusal!;
        Assert.That(row.Item, Is.Null);
        Assert.That(row.Key, Is.Null);
        Assert.That(ProofRunRefusals.SANITIZER_CODES, Does.Contain(refusal.Code));
        Assert.That(refusal.Row, Is.EqualTo(row.Line));
        Assert.That(refusal.Id, Is.EqualTo(row.Id));
        Assert.That(refusal.Field, Is.AnyOf("challenge", "solution", ""));
        Assert.That(refusal.Line, Is.GreaterThanOrEqualTo(0));
        Assert.That(refusal.Construct.Length, Is.LessThanOrEqualTo(ProofLangRuns.CONSTRUCT_CHARACTERS));
        Assert.That(refusal.Reason, Is.Not.Empty.And.No.Contain("\n"));
        Assert.That(refusal.Reason.Length, Is.LessThanOrEqualTo(REASON_CHARACTERS), refusal.Reason);
    }

    #endregion

    #region Tools

    /// <summary>An item as a node takes it: it sanitizes the texts again, in their own form, and makes the same key.</summary>
    private static void HoldItem(ProofItemSetRow row)
    {
        var item = row.Item!;
        Assert.That(item.Index, Is.EqualTo(row.Index));
        Assert.That(item.Id, Is.Not.Empty.And.EqualTo(row.Id));
        Assert.That(item.Expected, Is.EqualTo(row.Expected));
        Assert.That(item.Tags, Is.EqualTo(row.Tags));

        var challenge = ProofLangSanitizer.Challenge(item.Challenge);
        Assert.That(challenge.IsAccepted, Is.True, "a node takes the challenge again");
        Assert.That(ProofLangSanitizer.Solution(challenge.Value!, item.Solution).IsAccepted, Is.True, "a node takes the solution again");
        Assert.That(item.Open, Has.Count.LessThanOrEqualTo(ProofInputLimits.OPEN_ENTRIES));
        foreach (var entry in item.Open)
            Assert.That(ProofLangSanitizer.Open(entry).Value?.Text, Is.EqualTo(entry), "an entry is its own form");

        Assert.That(row.Key, Is.EqualTo(ProofKeys.Challenge(PROFILE, ProofLangAssembler.VERSION, item.Challenge, item.Open, ProofLangHeader.CHALLENGE_MAX_HEARTBEATS)));
    }

    private static void Hold(List<ProofItemSetRow> rows, ProofItemSetSummary summary, byte[] set)
    {
        Assert.That(summary.Rows, Is.EqualTo(rows.Count));
        Assert.That(rows.Select(row => row.Index), Is.EqualTo(Enumerable.Range(0, rows.Count)), "the rows' places, without a gap");
        Assert.That(rows.Select(row => row.Line), Is.Ordered.Ascending);
        Assert.That(summary.Accepted, Is.EqualTo(rows.Count(row => row.IsAccepted)));
        Assert.That(summary.Refused, Is.EqualTo(rows.Count(row => !row.IsAccepted)));
        Assert.That(summary.RefusalCodes.Values.Sum(), Is.EqualTo(summary.Refused));
        Assert.That(summary.Refusals, Has.Count.EqualTo(Math.Min(summary.Refused, ProofCheckPreflightData.MAX_REFUSALS)));

        // An id is one row's: the first one's that names it.
        var taken = rows.Where(row => row.Id.Length > 0 && row.Refusal?.Code != ProofRunRefusals.ID_DUPLICATE).Select(row => row.Id).ToList();
        if (rows.All(row => row.Refusal?.Code != ProofRunRefusals.ROW_MALFORMED))
            Assert.That(taken, Is.Unique);

        // The bytes a set is stated with: all of it, or the part before the row that cut it.
        var cut = rows.Count > 0 && rows[^1].Refusal?.Code is ProofRunRefusals.SET_TOO_LARGE or ProofRunRefusals.TOO_MANY_ITEMS;
        Assert.That(summary.Truncated, Is.EqualTo(cut));
        Assert.That(summary.BytesRead, cut ? Is.LessThan(set.Length) : Is.EqualTo(set.Length));
        Assert.That(summary.BytesReadSha256, Is.EqualTo(Sha256(set.AsSpan(0, (int)summary.BytesRead))));
    }

    #endregion
}
