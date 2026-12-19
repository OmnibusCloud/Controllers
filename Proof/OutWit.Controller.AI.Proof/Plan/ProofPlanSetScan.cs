using System.Globalization;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// One pass over an item set as every reader of a run makes it: the model's reader
/// (<see cref="ProofItemSetReader"/>) with the controller's profile, its summary, and how many challenge keys
/// the taken items have. It keeps 16 bytes of every key and no text.
/// </summary>
internal sealed class ProofPlanSetScan
{
    #region Constants

    /// <summary>The hexadecimal digits of 128 bits: as much of a key's SHA-256 as tells the keys of a set apart.</summary>
    private const int KEY_DIGITS = 32;

    private const int BUFFER_BYTES = 1 << 20;

    #endregion

    #region Fields

    private readonly HashSet<UInt128> m_keys = [];

    #endregion

    #region Constructors

    private ProofPlanSetScan(ProofItemSetSummary summary)
    {
        Summary = summary;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads a set to its end.
    /// </summary>
    /// <param name="path">The set's local file.</param>
    /// <param name="cancellation">The job's cancellation, looked at before every row.</param>
    /// <param name="taken">Told of every taken row, in the set's order; null to count only.</param>
    /// <param name="refused">Told of every refused row, in the set's order among the taken ones; null to count only.</param>
    /// <returns>What the set came to.</returns>
    /// <exception cref="IOException">The file could not be read.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static ProofPlanSetScan Read(string path, CancellationToken cancellation = default, Action<ProofItemSetRow>? taken = null, Action<ProofItemSetRow>? refused = null)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BUFFER_BYTES, FileOptions.SequentialScan);
        using var reader = new ProofItemSetReader(stream, ProofProfilePins.MANIFEST_SHA256);
        var scan = new ProofPlanSetScan(reader.Summary);
        while (reader.TryRead(out var row))
        {
            cancellation.ThrowIfCancellationRequested();
            if (!row.IsAccepted)
            {
                refused?.Invoke(row);
                continue;
            }

            scan.m_keys.Add(UInt128.Parse(row.Key.AsSpan(0, KEY_DIGITS), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            taken?.Invoke(row);
        }

        return scan;
    }

    #endregion

    #region Properties

    /// <summary>The rows, taken and refused, the bytes read and their digest.</summary>
    public ProofItemSetSummary Summary { get; }

    /// <summary>The distinct challenge keys of the taken items.</summary>
    public int Challenges => m_keys.Count;

    #endregion
}
