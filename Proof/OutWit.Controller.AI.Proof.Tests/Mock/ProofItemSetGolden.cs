using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The golden items as a lab would send them: an item set, one JSON line an item in the dataset's order,
/// the opened namespaces as the entries of <c>open</c> and the committed list's verdict as the label.
/// </summary>
internal static class ProofItemSetGolden
{
    #region Constants

    private const string OPEN = "open ";

    private static readonly JsonSerializerOptions OPTIONS = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    #endregion

    #region Functions

    /// <summary>The set. Ignores the calling test when the golden items are not on this machine (fails it on the build server).</summary>
    /// <returns>The set's bytes.</returns>
    public static byte[] Set()
    {
        var listed = ProofLeanGolden.Listed();
        var set = new StringBuilder();
        foreach (var line in File.ReadLines(ProofLangData.RequireGolden()))
        {
            using var item = JsonDocument.Parse(line);
            var id = item.RootElement.GetProperty("id").GetString()!;
            set.Append(JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["id"] = id,
                ["challenge"] = item.RootElement.GetProperty("challenge").GetString()!,
                ["solution"] = item.RootElement.GetProperty("solution").GetString()!,
                ["open"] = Entries(item.RootElement),
                ["expected"] = listed[id]["expect"] == ProofResultWords.ACCEPTED ? ProofResultWords.ACCEPTED : ProofRunWords.NOT_ACCEPTED
            }, OPTIONS)).Append('\n');
        }

        return Encoding.UTF8.GetBytes(set.ToString());
    }

    /// <summary>The entries of an item's field <c>open</c>: what stands behind <c>open</c> on each of the dataset's lines.</summary>
    /// <param name="item">The dataset's item.</param>
    /// <returns>The entries.</returns>
    public static List<string> Entries(JsonElement item)
    {
        return [.. item.GetProperty("opens").EnumerateArray().Select(open => open.GetString()!).Select(open => open.StartsWith(OPEN, StringComparison.Ordinal) ? open[OPEN.Length..] : open)];
    }

    #endregion
}
