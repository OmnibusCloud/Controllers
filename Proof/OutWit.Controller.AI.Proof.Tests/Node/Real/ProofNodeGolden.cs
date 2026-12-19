using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Node.Real;

/// <summary>
/// The golden package: the first items of the golden set's mixed order, but for those made with a budget or
/// a memory cap of their own, which one package cannot have; and a committed list of the exports the golden
/// jobs made of them on every platform (<c>golden-package.tsv</c>: the item, its challenge's export and its own,
/// by SHA-256, a hyphen where there is none).
/// </summary>
internal static class ProofNodeGolden
{
    #region Constants

    /// <summary>How many items the package has.</summary>
    public const int ITEMS = 40;

    /// <summary>The export of an item or a challenge that has none.</summary>
    public const string NONE = "-";

    private const string LIST = "golden-package.tsv";

    #endregion

    #region Functions

    /// <summary>The package's items as they travel, their indices in order.</summary>
    /// <returns>The items.</returns>
    public static List<ProofItemData> Items()
    {
        var listed = ProofLeanGolden.Listed();
        return [.. ProofLeanGolden.Texts().Where(item => IsOfThePackage(listed[Text(item, "id")]["rule"])).Take(ITEMS).Select((item, index) => new ProofItemData
        {
            Index = index,
            Id = Text(item, "id"),
            Challenge = Text(item, "challenge"),
            Solution = Text(item, "solution"),
            Open = [.. item.GetProperty("opens").EnumerateArray().Select(line => ProofLeanGolden.Open(line.GetString()!))]
        })];
    }

    /// <summary>The exports of the package's items, in its order.</summary>
    /// <returns>The item's id, the SHA-256 of its challenge's export, and that of its own.</returns>
    public static List<(string Id, string Challenge, string Item)> Exports()
    {
        return [.. File.ReadAllLines(Path.Combine(ProofTestPaths.TestsFolder(), "Node", "Real", LIST)).Skip(1).Select(line => line.Split('\t')).Select(cells => (cells[0], cells[1], cells[2]))];
    }

    /// <summary>The word a row is compared with the golden list by: the verdict; the execution where there is none; the list's word for an axiom the sanitizer refuses.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The word.</returns>
    public static string Word(ProofResultData row)
    {
        if (row.Status == ProofRunWords.REFUSED)
            return row.Code == ProofRefusalCodes.COMMAND_NOT_ALLOWED ? ProofResultWords.AXIOMS_REFUSED : row.Code;

        return row.Execution == ProofResultWords.COMPLETED ? row.Verdict : row.Execution;
    }

    private static bool IsOfThePackage(string rule)
    {
        return rule != ProofLeanGolden.MEMOUT_RULE && !rule.StartsWith(ProofLeanGolden.BUDGET_RULES, StringComparison.Ordinal);
    }

    private static string Text(JsonElement item, string field)
    {
        return item.GetProperty(field).GetString()!;
    }

    #endregion
}
