using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Run;

/// <summary>
/// A pool of three machines one of which lies, and a set whose challenges have four attempts each, every seventh of
/// them no proof, and every item a solution text of its own. Every test is one lie, told in a whole run through the
/// engine, and says what a lab reads afterwards.
/// </summary>
public abstract class ProofRunLyingTestBase
{
    #region Constants

    /// <summary>The items of a set.</summary>
    protected const int ITEMS = 130;

    /// <summary>The items of a challenge.</summary>
    protected const int ATTEMPTS = 4;

    #endregion

    #region Setup

    /// <summary>Starts a pool with a liar.</summary>
    [SetUp]
    public void SetupPool()
    {
        Host = new ProofRunHost();
        Host.TellTheTruth(ATTEMPTS);
        Liars = new ProofRunLiars(Host);
    }

    /// <summary>Ends it.</summary>
    [TearDown]
    public void TearDownPool()
    {
        Host.Dispose();
    }

    #endregion

    #region Tools

    private protected async Task<ProofSettledRun> RunAsync(ProofCheckOptionsData? options = null, int items = ITEMS)
    {
        var run = await Host.RunAsync(ProofRunDrive.Lines(items, ATTEMPTS).Select((line, index) => line.Replace("by trivial", $"by trivial -- {index}", StringComparison.Ordinal)), options);
        Assert.That(Liars.Told, Is.GreaterThan(0), "a lie was told");
        return run;
    }

    /// <summary>What the rows say that do not say the truth, each wording once, with how many rows say it.</summary>
    private protected static IReadOnlyList<string> Wordings(ProofSettledRun run)
    {
        return
        [
            .. ProofRunHost.Untrue(run).Select(row => row.Split(": ")).GroupBy(row => (ProofRunHost.IsFalse(int.Parse(row[0])) ? "false" : "true") + " item: " + row[1])
                .OrderBy(group => group.Key, StringComparer.Ordinal).Select(group => $"{group.Count()} x {group.Key}")
        ];
    }

    /// <summary>The wordings without their counts.</summary>
    private protected static IEnumerable<string> Say(ProofSettledRun run)
    {
        return Wordings(run).Select(wording => wording.Split(" x ")[1]);
    }

    /// <summary>The wordings of some rows only, each once.</summary>
    private protected static IEnumerable<string> Say(ProofSettledRun run, IReadOnlyCollection<int> rows)
    {
        return ProofRunHost.Untrue(run).Select(row => row.Split(": ")).Where(row => rows.Contains(int.Parse(row[0])))
            .Select(row => (ProofRunHost.IsFalse(int.Parse(row[0])) ? "false" : "true") + " item: " + row[1]).Distinct().Order(StringComparer.Ordinal);
    }

    #endregion

    #region Properties

    /// <summary>The pool.</summary>
    private protected ProofRunHost Host { get; private set; } = null!;

    /// <summary>The liar in it.</summary>
    private protected ProofRunLiars Liars { get; private set; } = null!;

    #endregion
}
