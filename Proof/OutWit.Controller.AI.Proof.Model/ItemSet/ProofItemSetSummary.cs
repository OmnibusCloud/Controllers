using System.Collections.ObjectModel;

namespace OutWit.Controller.AI.Proof.Model.ItemSet;

/// <summary>
/// What a reader has seen of an item set so far: the rows, taken and refused, the refusals by code with
/// the first of them in full, the bytes and their SHA-256, and whether a limit cut the set. The reader
/// keeps it while it reads: look at it between two rows, or when the set has ended. It is bounded
/// whatever the set holds.
/// </summary>
public sealed class ProofItemSetSummary
{
    #region Fields

    private readonly Dictionary<string, int> m_codes = new(StringComparer.Ordinal);
    private readonly List<ProofRefusalData> m_refusals = [];

    #endregion

    #region Constructors

    internal ProofItemSetSummary()
    {
        RefusalCodes = new ReadOnlyDictionary<string, int>(m_codes);
        Refusals = m_refusals.AsReadOnly();
    }

    #endregion

    #region Functions

    /// <summary>Counts one row.</summary>
    /// <param name="row">The row the reader has just read.</param>
    internal void Add(ProofItemSetRow row)
    {
        Rows++;
        if (row.IsAccepted)
        {
            Accepted++;
            return;
        }

        Refused++;
        m_codes[row.Refusal.Code] = m_codes.GetValueOrDefault(row.Refusal.Code) + 1;

        // A copy: the row's own record is the caller's to keep or to change.
        if (m_refusals.Count < ProofCheckPreflightData.MAX_REFUSALS)
            m_refusals.Add(row.Refusal.Clone());
    }

    #endregion

    #region Properties

    /// <summary>The rows read, taken and refused. Blank lines are no rows.</summary>
    public int Rows { get; private set; }

    /// <summary>The rows that were taken.</summary>
    public int Accepted { get; private set; }

    /// <summary>The rows that were refused, the one that cut the set among them.</summary>
    public int Refused { get; private set; }

    /// <summary>The refused rows by the code of their refusal.</summary>
    public IReadOnlyDictionary<string, int> RefusalCodes { get; }

    /// <summary>The first refusals in full, in the set's order, at most <see cref="ProofCheckPreflightData.MAX_REFUSALS"/>; the ones behind them are only counted.</summary>
    public IReadOnlyList<ProofRefusalData> Refusals { get; }

    /// <summary>Whether a limit cut the set: the last row is the refused one that crossed it, and nothing behind it was read.</summary>
    public bool Truncated { get; internal set; }

    /// <summary>
    /// The bytes of the rows read so far, with the blank lines, the line ends and a byte order mark: at the
    /// end the size of the set, or of its part before the row that crossed a limit.
    /// </summary>
    public long BytesRead { get; internal set; }

    /// <summary>The SHA-256 of those bytes; empty until the set has ended.</summary>
    public string BytesReadSha256 { get; internal set; } = "";

    #endregion
}
