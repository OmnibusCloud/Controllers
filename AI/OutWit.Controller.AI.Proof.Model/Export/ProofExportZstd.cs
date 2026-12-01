namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// The pre-check of an export that arrives compressed with zstd: the same rules and the same
/// verdict as <see cref="ProofExportPrecheck"/>, decompressing as it reads, with the SHA-256 of
/// both the compressed bytes and the export computed on the way. Nothing is written anywhere.
/// <para>
/// A compressed form that cannot be decompressed is a refusal, not an exception: as a broken
/// meta line when nothing of the export could be read, as a broken line after that. A frame may
/// ask for a window of up to 128 MiB, which is the most the decoder then holds.
/// </para>
/// <para>
/// Only these entries use the zstd library (ZstdSharp).
/// </para>
/// </summary>
public static class ProofExportZstd
{
    #region Functions

    /// <summary>
    /// Checks an export read from its compressed form.
    /// </summary>
    /// <param name="blob">The compressed bytes. Read forward only, to the end or to a ceiling; not closed.</param>
    /// <param name="expectations">What the export is held to.</param>
    /// <param name="limits">How much is taken before a refusal; null: the ceilings of a submitted export.</param>
    /// <param name="progress">Told the compressed bytes read so far, after every block read; null: nobody is told.</param>
    /// <param name="cancellation">Ends the run without a verdict.</param>
    /// <returns>The verdict: accepted with the counts and both digests, or the first rule broken.</returns>
    /// <exception cref="ArgumentNullException">The stream or the expectations are null.</exception>
    /// <exception cref="OperationCanceledException">The run was cancelled.</exception>
    public static ProofExportCheckData Check(Stream blob, ProofExportExpectations expectations, ProofExportLimits? limits = null, Action<long>? progress = null,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(blob);
        ArgumentNullException.ThrowIfNull(expectations);

        limits ??= ProofExportLimits.Default;
        return Check(blob, expectations, limits, progress, cancellation, null, out _);
    }

    /// <summary>
    /// Looks at the first line of an export read from its compressed form, and decompresses no
    /// more than that line (at most the longest line allowed and a block beside it).
    /// </summary>
    /// <param name="blob">The compressed bytes. Read forward only; not closed.</param>
    /// <param name="expectations">What the line is held to: the Lean version and git hash.</param>
    /// <param name="limits">How much is taken before a refusal; null: the ceilings of a submitted export.</param>
    /// <param name="cancellation">Ends the look without an answer.</param>
    /// <returns>What the first line says, with the verdict the whole check would give that line.</returns>
    /// <exception cref="ArgumentNullException">The stream or the expectations are null.</exception>
    /// <exception cref="OperationCanceledException">The look was cancelled.</exception>
    public static ProofExportMetaData ReadMeta(Stream blob, ProofExportExpectations expectations, ProofExportLimits? limits = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(blob);
        ArgumentNullException.ThrowIfNull(expectations);

        limits ??= ProofExportLimits.Default;
        using var compressed = new ProofExportBytes(blob, Ceiling(expectations, limits), null, cancellation);
        using var source = new ProofExportZstdSource(compressed);
        using var export = new ProofExportBytes(source, limits.MaxBytes, null, cancellation);
        return ProofExportRun.Look(export, compressed, () => source.Damaged, expectations, limits);
    }

    /// <summary>
    /// Checks an export read from its compressed form, with the seams a test needs.
    /// </summary>
    /// <param name="blob">The compressed bytes.</param>
    /// <param name="expectations">What the export is held to.</param>
    /// <param name="limits">How much is taken before a refusal.</param>
    /// <param name="progress">Told the compressed bytes read so far.</param>
    /// <param name="cancellation">Ends the run without a verdict.</param>
    /// <param name="hash">A hash for the repeated-entry table in place of its own; null otherwise.</param>
    /// <param name="entries">The repeated-entry rule as the run left it.</param>
    /// <returns>The verdict.</returns>
    internal static ProofExportCheckData Check(Stream blob, ProofExportExpectations expectations, ProofExportLimits limits, Action<long>? progress,
        CancellationToken cancellation, Func<ulong, ulong>? hash, out ProofExportEntries entries)
    {
        using var compressed = new ProofExportBytes(blob, Ceiling(expectations, limits), progress, cancellation);
        using var source = new ProofExportZstdSource(compressed);
        using var export = new ProofExportBytes(source, limits.MaxBytes, null, cancellation);
        return ProofExportRun.Check(export, compressed, () => source.Damaged, expectations, limits, hash, out entries);
    }

    /// <summary>The most compressed bytes taken: the size the caller states, when it states one, and never more than the limit.</summary>
    private static long Ceiling(ProofExportExpectations expectations, ProofExportLimits limits)
    {
        return expectations.BlobBytes > 0 ? Math.Min(expectations.BlobBytes, limits.MaxBlobBytes) : limits.MaxBlobBytes;
    }

    #endregion
}
