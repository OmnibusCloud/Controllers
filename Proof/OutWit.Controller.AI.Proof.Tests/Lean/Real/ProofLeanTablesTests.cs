using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// The tables of the language layer against the token table of the profile's environment
/// (Mathlib and the controller's module imported), as the tool <c>WitProofTokens.lean</c> wrote it:
/// every token that starts with a hash sign must be a command of the layer's table of hash
/// commands, and every token a parser of the category <c>command</c> starts with must be a
/// keyword of a command of the layer, a modifier or a command of a hash sign; else it is one of the
/// reviewed lines of <c>Lean/Real/table-exceptions.tsv</c>, with its reason. A line whose reason
/// starts with <c>gap:</c> is a token the layer's tables lack and should hold: those are printed
/// apart, and the test fails on any, so the layer's tables lack no token of the profile. What the
/// layer holds and the profile lacks is printed. The axioms of the same environment are held to the
/// controller's pinned list, which a run's axiom policy is checked by. Runs on Linux with the reading
/// of the tokens.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofLeanGoldenTests.FRESH)]
[NonParallelizable]
public sealed class ProofLeanTablesTests
{
    #region Constants

    private const string EXCEPTIONS = "table-exceptions.tsv";
    private const string GAP = "gap:";
    private const char HASH = '#';

    #endregion

    #region Tests

    [Test]
    public void EveryHashTokenOfTheProfileIsACommandOfTheLayerTest()
    {
        if (!OperatingSystem.IsLinux())
            Assert.Pass("the tables are the same on every platform: they are compared on Linux.");

        var (tokens, _, _) = Read();
        var exceptions = Exceptions();
        var hashes = tokens.Where(token => token.Length > 1 && token[0] == HASH).ToHashSet(StringComparer.Ordinal);
        var missing = hashes.Where(token => !ProofLangHashCommands.ALL.Contains(token) && !exceptions.ContainsKey(token)).Order(StringComparer.Ordinal).ToList();
        var lacking = ProofLangHashCommands.ALL.Where(entry => !hashes.Contains(entry)).Order(StringComparer.Ordinal).ToList();

        TestContext.Out.WriteLine($"tokens of the profile: {tokens.Count}; of them starting with a hash sign: {hashes.Count}");
        TestContext.Out.WriteLine($"in the profile and neither in the layer's table nor the exceptions: {missing.Count}: {string.Join(" ", missing)}");
        Print(exceptions, hashes);
        TestContext.Out.WriteLine($"in the layer's table and not in the profile: {lacking.Count}: {string.Join(" ", lacking)}");

        Assert.That(missing, Is.Empty, "every hash token of the profile is a command of the layer's table, or an exception with its reason");
    }

    [Test]
    public void EveryTokenThatStartsACommandIsTheLayersTest()
    {
        if (!OperatingSystem.IsLinux())
            Assert.Pass("the tables are the same on every platform: they are compared on Linux.");

        var (tokens, commands, kinds) = Read();
        var exceptions = Exceptions();
        var starts = commands.Where(tokens.Contains).ToHashSet(StringComparer.Ordinal);
        var known = ProofLangWords.COMMANDS.Concat(ProofLangWords.MODIFIERS).Concat(ProofLangHashCommands.ALL).ToHashSet(StringComparer.Ordinal);
        var missing = starts.Where(token => !known.Contains(token) && !exceptions.ContainsKey(token)).Order(StringComparer.Ordinal).ToList();
        var lacking = ProofLangWords.COMMANDS.Where(word => !starts.Contains(word)).Order(StringComparer.Ordinal).ToList();
        var gaps = exceptions.Where(pair => pair.Value.StartsWith(GAP, StringComparison.Ordinal)).Select(pair => pair.Key).Order(StringComparer.Ordinal).ToList();
        var stale = exceptions.Keys.Where(token => !starts.Contains(token) && !(token.Length > 1 && token[0] == HASH && tokens.Contains(token))).Order(StringComparer.Ordinal).ToList();

        TestContext.Out.WriteLine($"first tokens of the parsers of commands: {commands.Count}, of them tokens: {starts.Count}");
        TestContext.Out.WriteLine($"in the profile and neither in the layer's tables nor the exceptions: {missing.Count}");
        foreach (var token in missing)
            TestContext.Out.WriteLine($"  {token}: {string.Join(", ", kinds.GetValueOrDefault(token) ?? [])}");

        Print(exceptions, starts);
        TestContext.Out.WriteLine($"keywords of commands in the layer and not among the profile's first tokens: {lacking.Count}: {string.Join(" ", lacking)}");
        TestContext.Out.WriteLine($"first tokens of commands that are not tokens: {string.Join(" ", commands.Where(command => !tokens.Contains(command)).Order(StringComparer.Ordinal))}");

        Assert.Multiple(() =>
        {
            Assert.That(missing, Is.Empty, "every token that starts a command of the profile is the layer's, or an exception with its reason");
            Assert.That(gaps, Is.Empty, "the layer's tables lack no token of the profile: no exception is a gap");
            Assert.That(stale, Is.Empty, "every exception is a token of the profile that starts a command or with a hash sign");
        });
    }

    [Test]
    public void TheAxiomsOfTheProfileAreThePinnedOnesTest()
    {
        if (!OperatingSystem.IsLinux())
            Assert.Pass("the axioms are the same on every platform: they are compared on Linux.");

        using var tables = JsonDocument.Parse(ProofLeanTokensTests.Tables());
        var axioms = tables.RootElement.GetProperty("axioms").EnumerateArray().Select(axiom => axiom.GetString()!).Order(StringComparer.Ordinal).ToList();

        TestContext.Out.WriteLine($"axioms of the profile a theorem can rest on: {axioms.Count}: {string.Join(" ", axioms)}");
        Assert.That(axioms, Is.EqualTo(ProofProfilePins.Axioms.Order(StringComparer.Ordinal)), "a policy that names another axiom is refused before a run: the list must be the profile's");
    }

    #endregion

    #region Tools

    private static (HashSet<string> Tokens, List<string> Commands, Dictionary<string, List<string>> Kinds) Read()
    {
        using var tables = JsonDocument.Parse(ProofLeanTokensTests.Tables());
        var root = tables.RootElement;
        var tokens = root.GetProperty("tokens").EnumerateArray().Select(token => token.GetString()!).ToHashSet(StringComparer.Ordinal);
        var commands = root.GetProperty("commands").EnumerateArray().Select(command => command.GetString()!).Distinct().ToList();
        var kinds = root.GetProperty("kinds").EnumerateObject()
            .ToDictionary(pair => pair.Name, pair => pair.Value.EnumerateArray().Select(kind => kind.GetString()!).Order(StringComparer.Ordinal).ToList(), StringComparer.Ordinal);
        return (tokens, commands, kinds);
    }

    /// <summary>The reviewed lines: a token, a tab, the reason.</summary>
    private static Dictionary<string, string> Exceptions()
    {
        var path = Path.Combine(ProofTestPaths.TestsFolder(), "Lean", "Real", EXCEPTIONS);
        return File.ReadAllLines(path)
            .Where(line => line.Length > 0 && !line.StartsWith('%'))
            .Select(line => line.Split('\t', 2))
            .ToDictionary(cells => cells[0], cells => cells.Length > 1 ? cells[1] : "", StringComparer.Ordinal);
    }

    /// <summary>Prints the exceptions among some tokens: the gaps apart.</summary>
    private static void Print(Dictionary<string, string> exceptions, HashSet<string> among)
    {
        var used = exceptions.Where(pair => among.Contains(pair.Key)).OrderBy(pair => pair.Key, StringComparer.Ordinal).ToList();
        var gaps = used.Where(pair => pair.Value.StartsWith(GAP, StringComparison.Ordinal)).ToList();
        TestContext.Out.WriteLine($"exceptions among them: {used.Count - gaps.Count}: {string.Join(" ", used.Except(gaps).Select(pair => pair.Key))}");
        TestContext.Out.WriteLine($"gaps of the layer among them: {gaps.Count}");
        foreach (var (token, reason) in gaps)
            TestContext.Out.WriteLine($"  {token}: {reason}");
    }

    #endregion
}
