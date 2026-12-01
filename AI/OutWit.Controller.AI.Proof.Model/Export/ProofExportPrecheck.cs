namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// The structural pre-check of a Lean export (the NDJSON a Lean exporter writes, format 3.1): it
/// reads an export once, from a stream that need not seek, before any kernel does, refuses
/// everything that is not the exporter's canonical form, and counts what it read. It is no
/// kernel: an export that is well formed and wrong is accepted here.
/// <para>
/// Nothing an export holds makes an entry throw: a broken rule is a verdict with the rule's
/// code. What does end a run without a verdict is the caller's own: a cancellation
/// (<see cref="OperationCanceledException"/>), an exception of the stream it gave, or of its
/// progress callback.
/// </para>
/// <para>
/// These entries read an export that is not compressed, and need nothing but the runtime; an
/// export compressed with zstd goes to <see cref="ProofExportZstd"/>.
/// </para>
/// </summary>
public static class ProofExportPrecheck
{
    #region Functions

    /// <summary>
    /// Checks an export.
    /// </summary>
    /// <param name="export">The export's bytes. Read forward only, to the end or to a ceiling; not closed.</param>
    /// <param name="expectations">What the export is held to.</param>
    /// <param name="limits">How much is taken before a refusal; null: the ceilings of a submitted export.</param>
    /// <param name="progress">Told the bytes read from <paramref name="export"/> so far, after every block read; null: nobody is told.</param>
    /// <param name="cancellation">Ends the run without a verdict.</param>
    /// <returns>The verdict: accepted with the counts and the SHA-256 of the bytes, or the first rule broken.</returns>
    /// <exception cref="ArgumentNullException">The stream or the expectations are null.</exception>
    /// <exception cref="OperationCanceledException">The run was cancelled.</exception>
    public static ProofExportCheckData Check(Stream export, ProofExportExpectations expectations, ProofExportLimits? limits = null, Action<long>? progress = null,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(export);
        ArgumentNullException.ThrowIfNull(expectations);

        return Check(export, expectations, limits ?? ProofExportLimits.Default, progress, cancellation, null, out _);
    }

    /// <summary>
    /// Looks at the first line of an export, and reads no more of the export than that line (at
    /// most the longest line allowed and a block beside it).
    /// </summary>
    /// <param name="export">The export's bytes. Read forward only; not closed.</param>
    /// <param name="expectations">What the line is held to: the Lean version and git hash.</param>
    /// <param name="limits">How much is taken before a refusal; null: the ceilings of a submitted export.</param>
    /// <param name="cancellation">Ends the look without an answer.</param>
    /// <returns>What the first line says, with the verdict the whole check would give that line.</returns>
    /// <exception cref="ArgumentNullException">The stream or the expectations are null.</exception>
    /// <exception cref="OperationCanceledException">The look was cancelled.</exception>
    public static ProofExportMetaData ReadMeta(Stream export, ProofExportExpectations expectations, ProofExportLimits? limits = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(export);
        ArgumentNullException.ThrowIfNull(expectations);

        limits ??= ProofExportLimits.Default;
        using var bytes = new ProofExportBytes(export, limits.MaxBytes, null, cancellation);
        return ProofExportRun.Look(bytes, null, null, expectations, limits);
    }

    /// <summary>
    /// Checks an export, with the seams a test needs.
    /// </summary>
    /// <param name="export">The export's bytes.</param>
    /// <param name="expectations">What the export is held to.</param>
    /// <param name="limits">How much is taken before a refusal.</param>
    /// <param name="progress">Told the bytes read so far.</param>
    /// <param name="cancellation">Ends the run without a verdict.</param>
    /// <param name="hash">A hash for the repeated-entry table in place of its own; null otherwise.</param>
    /// <param name="entries">The repeated-entry rule as the run left it.</param>
    /// <returns>The verdict.</returns>
    internal static ProofExportCheckData Check(Stream export, ProofExportExpectations expectations, ProofExportLimits limits, Action<long>? progress,
        CancellationToken cancellation, Func<ulong, ulong>? hash, out ProofExportEntries entries)
    {
        using var bytes = new ProofExportBytes(export, limits.MaxBytes, progress, cancellation);
        return ProofExportRun.Check(bytes, null, null, expectations, limits, hash, out entries);
    }

    #endregion
}
