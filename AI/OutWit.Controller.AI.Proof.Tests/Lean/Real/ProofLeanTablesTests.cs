using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// The tables of the language layer against the token table of the profile's environment
/// (Mathlib and the controller's module imported), as the tool <c>WitProofTokens.lean</c> wrote it:
/// every token that starts with a hash sign must be a command of the layer's table of hash
/// commands, and every token a parser of the category <c>command</c> starts with must be a
/// keyword of a command of the layer, a modifier, a command of a hash sign, or one of the reviewed
/// exceptions of <c>Lean/Real/command-exceptions.tsv</c>, each with its reason. What the layer
/// holds and the profile lacks is printed. Runs on Linux with the reading of the tokens.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[NonParallelizable]
public sealed class ProofLeanTablesTests
{
    #region Constants

    private const string EXCEPTIONS = "command-exceptions.tsv";
    private const char HASH = '#';

    #endregion

    #region Tests

    [Test]
    public void EveryHashTokenOfTheProfileIsACommandOfTheLayerTest()
    {
        if (!OperatingSystem.IsLinux())
            Assert.Pass("the tables are the same on every platform: they are compared on Linux.");

        var (tokens, _) = Read();
        var hashes = tokens.Where(token => token.Length > 1 && token[0] == HASH).ToHashSet(StringComparer.Ordinal);
        var missing = hashes.Where(token => !ProofLangHashCommands.ALL.Contains(token)).Order(StringComparer.Ordinal).ToList();
        var lacking = ProofLangHashCommands.ALL.Where(entry => !hashes.Contains(entry)).Order(StringComparer.Ordinal).ToList();

        TestContext.Out.WriteLine($"tokens of the profile: {tokens.Count}; of them starting with a hash sign: {hashes.Count}");
        TestContext.Out.WriteLine($"in the profile and not in the layer's table: {missing.Count}: {string.Join(" ", missing)}");
        TestContext.Out.WriteLine($"in the layer's table and not in the profile: {lacking.Count}: {string.Join(" ", lacking)}");

        Assert.That(missing, Is.Empty, "every hash command of the profile is in the layer's table");
    }

    [Test]
    public void EveryTokenThatStartsACommandIsTheLayersTest()
    {
        if (!OperatingSystem.IsLinux())
            Assert.Pass("the tables are the same on every platform: they are compared on Linux.");

        var (tokens, commands) = Read();
        var exceptions = Exceptions();
        var starts = commands.Where(tokens.Contains).ToHashSet(StringComparer.Ordinal);
        var known = ProofLangWords.COMMANDS.Concat(ProofLangWords.MODIFIERS).Concat(ProofLangHashCommands.ALL).ToHashSet(StringComparer.Ordinal);
        var missing = starts.Where(token => !known.Contains(token) && !exceptions.ContainsKey(token)).Order(StringComparer.Ordinal).ToList();
        var lacking = ProofLangWords.COMMANDS.Where(word => !starts.Contains(word)).Order(StringComparer.Ordinal).ToList();
        var stale = exceptions.Keys.Where(token => !starts.Contains(token)).Order(StringComparer.Ordinal).ToList();

        TestContext.Out.WriteLine($"first tokens of the parsers of commands: {commands.Count}, of them tokens: {starts.Count}");
        TestContext.Out.WriteLine($"in the profile and not in the layer's tables nor the exceptions: {missing.Count}: {string.Join(" ", missing)}");
        TestContext.Out.WriteLine($"the exceptions: {exceptions.Count}: {string.Join(" ", exceptions.Keys.Order(StringComparer.Ordinal))}");
        TestContext.Out.WriteLine($"keywords of commands in the layer and not in the profile: {lacking.Count}: {string.Join(" ", lacking)}");
        TestContext.Out.WriteLine($"first tokens of commands that are not tokens: {string.Join(" ", commands.Where(command => !tokens.Contains(command)).Order(StringComparer.Ordinal))}");

        Assert.Multiple(() =>
        {
            Assert.That(missing, Is.Empty, "every token that starts a command of the profile is the layer's, or an exception with its reason");
            Assert.That(stale, Is.Empty, "every exception is a token that starts a command of the profile");
        });
    }

    #endregion

    #region Tools

    private static (HashSet<string> Tokens, List<string> Commands) Read()
    {
        using var tables = JsonDocument.Parse(ProofLeanTokensTests.Tables());
        var tokens = tables.RootElement.GetProperty("tokens").EnumerateArray().Select(token => token.GetString()!).ToHashSet(StringComparer.Ordinal);
        var commands = tables.RootElement.GetProperty("commands").EnumerateArray().Select(command => command.GetString()!).Distinct().ToList();
        return (tokens, commands);
    }

    /// <summary>The reviewed exceptions: a token, a tab, the reason it starts a command the layer need not know.</summary>
    private static Dictionary<string, string> Exceptions()
    {
        var path = Path.Combine(ProofTestPaths.TestsFolder(), "Lean", "Real", EXCEPTIONS);
        return File.ReadAllLines(path)
            .Where(line => line.Length > 0 && !line.StartsWith('%'))
            .Select(line => line.Split('\t', 2))
            .ToDictionary(cells => cells[0], cells => cells.Length > 1 ? cells[1] : "", StringComparer.Ordinal);
    }

    #endregion
}
