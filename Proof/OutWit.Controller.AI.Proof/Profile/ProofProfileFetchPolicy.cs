namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// How patient a fetch is: how often it asks again, how long it waits in between, and how long an
/// answer may be silent. Every figure is a bound: a fetch that cannot go on ends.
/// </summary>
internal sealed class ProofProfileFetchPolicy
{
    #region Properties

    /// <summary>How many attempts in a row may bring less than <see cref="Progress"/> before the fetch gives up.</summary>
    public int Barren { get; init; } = 5;

    /// <summary>How many attempts one fetch makes at most, whatever they bring.</summary>
    public int Attempts { get; init; } = 40;

    /// <summary>How many bytes an attempt must bring to count as one that went on: a line that breaks every few minutes still ends with the archive.</summary>
    public long Progress { get; init; } = 1 << 20;

    /// <summary>The wait after the first barren attempt; it doubles with each further one. An attempt that went on is followed by this wait.</summary>
    public TimeSpan Delay { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>The longest wait between two attempts, whatever the server asks for.</summary>
    public TimeSpan LongestDelay { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>How long a server may be silent: before the head of its answer, and between two reads of the body.</summary>
    public TimeSpan Stall { get; init; } = TimeSpan.FromSeconds(60);

    #endregion
}
