using System.Diagnostics.CodeAnalysis;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Model.ItemSet;

/// <summary>
/// Reads the item set of a <c>check</c> run: UTF-8 JSON lines, one item a line (the schema of an item is
/// published beside this package's documentation). One code reads a set wherever one is read, before a
/// run, when it is cut into packages and when its rows are settled, so the same bytes give the same rows
/// each time: the same places, the same keys, the same refusals.
/// <para>
/// A row is an item, its texts held to the language layer (<see cref="Lang.ProofLangSanitizer"/>) and
/// its challenge key made, or one refusal with a fixed code (<see cref="ProofRunRefusals.SANITIZER_CODES"/>)
/// and a fixed sentence. <b>The order of the refusals</b> is fixed: of several faults a row is refused
/// for the first one here, wherever in the line its members stand.
/// </para>
/// <list type="number">
/// <item>The set: <c>set_too_large</c>, the line inside which the set passes
/// <see cref="ProofInputLimits.ITEM_SET_BYTES"/>; then <c>too_many_items</c>, the row behind the last one
/// of <see cref="ProofInputLimits.ITEMS"/>. Nothing of such a line is read, no id either, and nothing
/// behind it: it is the set's last row (<see cref="ProofItemSetSummary.Truncated"/>).</item>
/// <item>The line: <c>row_too_long</c>, then <c>row_malformed</c> (no valid UTF-8, not one JSON object;
/// then a field given twice).</item>
/// <item>The id: <c>id_invalid</c> (a value that is no id, of another type too), then
/// <c>id_duplicate</c>. Every row whose id reads takes it, a refused row too.</item>
/// <item>The fields: <c>field_missing</c>, then <c>field_invalid</c>, then <c>field_not_allowed</c>; of
/// two fields with one fault the earlier one of id, challenge, solution, open, expected, tags, and of two
/// names that are no field the first in the line.</item>
/// <item>The texts: the challenge, then the solution, then the entries of <c>open</c> in their order,
/// each refused as the language layer refuses it: for its size, then for a character it may not hold,
/// then for the first place that breaks a rule.</item>
/// </list>
/// <para>
/// <b>What a set costs.</b> A set is read once from its start to its end, or to the limit that cuts it.
/// Held in memory are one line of at most 16 MiB, the texts of one row (a challenge, a solution and 16
/// entries: well under 1 MB), an id's first 128 bits and its line for each row (some 70 MB for a million),
/// and a summary of bounded size. A line is walked without recursion, and a text longer than its kind may
/// be is not made.
/// </para>
/// <para>
/// Nothing is thrown for what a set holds. An <see cref="IOException"/> of the stream is the caller's.
/// </para>
/// </summary>
public sealed class ProofItemSetReader : IDisposable
{
    #region Fields

    private readonly ProofItemSetLines m_lines;
    private readonly ProofItemSetBuilder m_builder;
    private readonly long m_maxBytes;
    private readonly int m_maxItems;
    private bool m_ended;
    private bool m_disposed;

    #endregion

    #region Constructors

    /// <summary>
    /// Creates a reader of an item set.
    /// </summary>
    /// <param name="stream">The set, at its start; the caller owns the stream.</param>
    /// <param name="profileManifestSha256">The SHA-256 of the profile's environment manifest, which the challenge keys are made with: 64 lower-case hexadecimal digits.</param>
    /// <exception cref="ArgumentNullException">There is no stream, or no digest.</exception>
    /// <exception cref="ArgumentException">The digest is none.</exception>
    public ProofItemSetReader(Stream stream, string profileManifestSha256)
        : this(stream, profileManifestSha256, ProofInputLimits.ITEM_SET_BYTES, ProofInputLimits.ITEMS)
    {
    }

    /// <summary>
    /// Creates a reader of an item set held to bounds of the caller's own: the tests meet the set's
    /// bounds without making gigabytes.
    /// </summary>
    /// <param name="stream">The set, at its start; the caller owns the stream.</param>
    /// <param name="profileManifestSha256">The SHA-256 of the profile's environment manifest.</param>
    /// <param name="maxBytes">The most bytes of the set.</param>
    /// <param name="maxItems">The most items of the set.</param>
    /// <exception cref="ArgumentNullException">There is no stream, or no digest.</exception>
    /// <exception cref="ArgumentException">The digest is none.</exception>
    internal ProofItemSetReader(Stream stream, string profileManifestSha256, long maxBytes, int maxItems)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(profileManifestSha256);
        if (!ProofJsonOut.IsDigest(profileManifestSha256))
            throw new ArgumentException("The digest of a profile's manifest is 64 lower-case hexadecimal digits.", nameof(profileManifestSha256));

        m_maxBytes = maxBytes;
        m_maxItems = maxItems;
        m_lines = new ProofItemSetLines(stream, ProofInputLimits.ITEM_LINE_BYTES, maxBytes);
        m_builder = new ProofItemSetBuilder(profileManifestSha256);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads the next row of the set.
    /// </summary>
    /// <param name="row">The row: an item or a refusal. Null when the set has no more rows.</param>
    /// <returns>False when the set has ended, at its end or behind the row that crossed a limit.</returns>
    /// <exception cref="IOException">The stream could not be read.</exception>
    /// <exception cref="ObjectDisposedException">The reader was disposed before the set had ended.</exception>
    public bool TryRead([NotNullWhen(true)] out ProofItemSetRow? row)
    {
        row = null;
        if (m_ended)
            return false;

        ObjectDisposedException.ThrowIf(m_disposed, this);
        if (!m_lines.MoveNext())
        {
            End();
            return false;
        }

        // A row's line is an int of the documents. Only a set of more than two gigabytes of blank lines has
        // a line past the largest one: such a line is numbered as that one, never as a number that wrapped.
        var number = (int)Math.Min(m_lines.Number, int.MaxValue);
        var index = Summary.Rows;

        if (m_lines.PastBound || index >= m_maxItems)
        {
            row = m_lines.PastBound ? ProofItemSetBuilder.TooLarge(number, index, m_maxBytes) : ProofItemSetBuilder.TooMany(number, index, m_maxItems);
            Summary.Add(row);
            Summary.Truncated = true;
            End();
            return true;
        }

        m_lines.Take();
        row = m_lines.TooLong ? ProofItemSetBuilder.TooLong(number, index) : m_builder.Build(m_lines.Line, number, index);
        Summary.Add(row);
        Summary.BytesRead = m_lines.BytesTaken;
        return true;
    }

    /// <summary>Lets go of the digest's state. The stream stays open: it is the caller's.</summary>
    public void Dispose()
    {
        m_disposed = true;
        m_lines.Dispose();
    }

    #endregion

    #region Tools

    private void End()
    {
        m_ended = true;
        Summary.BytesRead = m_lines.BytesTaken;
        Summary.BytesReadSha256 = m_lines.DigestTaken();
    }

    #endregion

    #region Properties

    /// <summary>What has been read so far, counted; complete when <see cref="TryRead"/> has returned false.</summary>
    public ProofItemSetSummary Summary { get; } = new();

    #endregion
}
