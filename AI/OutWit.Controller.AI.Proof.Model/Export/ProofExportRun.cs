namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// One run of the pre-check over an export: every line once, in order, until a rule is broken
/// or the stream ends; then the rules of the export as a whole; then the verdict. The entries of
/// <see cref="ProofExportPrecheck"/> and <see cref="ProofExportZstd"/> come here with the
/// stream wrapped as they need it.
/// </summary>
internal static class ProofExportRun
{
    #region Functions

    /// <summary>
    /// Checks an export.
    /// </summary>
    /// <param name="export">The export's bytes, decompressed, as they are read.</param>
    /// <param name="blob">The compressed form the export is read from; null when it came plain.</param>
    /// <param name="damaged">Says whether the compressed form could not be read on; null when the export came plain.</param>
    /// <param name="expectations">What the export is held to.</param>
    /// <param name="limits">How much is taken before a refusal.</param>
    /// <param name="hash">A hash for the repeated-entry table in place of its own, for a test; null otherwise.</param>
    /// <param name="entries">The repeated-entry rule as the run left it: what its table held.</param>
    /// <returns>The verdict.</returns>
    public static ProofExportCheckData Check(ProofExportBytes export, ProofExportBytes? blob, Func<bool>? damaged, ProofExportExpectations expectations,
        ProofExportLimits limits, Func<ulong, ulong>? hash, out ProofExportEntries entries)
    {
        var refusal = new ProofExportRefusal();
        var theorems = new ProofExportTheorems(expectations.Theorems ?? []);
        entries = new ProofExportEntries(ProofExportTable.SlotsFor(expectations.Bytes, limits.MaxDuplicateEntries), limits.MaxDuplicateEntries, hash);
        var book = new ProofExportBook(refusal, theorems, entries, limits.MaxTermDepth);
        var reader = new ProofExportLine(refusal, book, new ProofExportTerms(book, theorems, limits.MaxLiteralDigits), new ProofExportDeclarations(book), limits.MaxJsonDepth);
        var lines = new ProofExportLines(export, limits.MaxLineBytes);

        long count = 0;
        long refused = 0;
        while (lines.Next(out var line))
        {
            // What is left when the stream was stopped, and did not end, is no line of the export.
            if (lines.Cut && Stopped(export, blob, damaged))
                break;

            count++;
            if (count > limits.MaxLines)
                refusal.Set(ProofExportCodes.TOO_LARGE, $"more than {limits.MaxLines} lines");
            else if (count == 1)
                Meta(line, expectations, limits, refusal);
            else
                reader.Read(line);

            if (refusal.Code != null)
            {
                refused = count;
                break;
            }
        }

        if (refusal.Code == null && lines.TooLong)
        {
            refused = count + 1;
            refusal.Set(ProofExportCodes.LINE_TOO_LONG, $"a line of more than {limits.MaxLineBytes} bytes");
        }

        if (refusal.Code == null && !End(export, blob, damaged, lines, theorems, count, limits, refusal) && lines.Cut && !Stopped(export, blob, damaged))
            refused = count;

        var verdict = refusal.Code == null ? Accepted(book, lines, count) : new ProofExportCheckData { Verdict = refusal.Code, Line = refused, Reason = refusal.Reason };
        Digests(verdict, export, blob, damaged);
        return verdict;
    }

    /// <summary>
    /// Looks at the first line of an export and reads no further.
    /// </summary>
    /// <param name="export">The export's bytes, decompressed, as they are read.</param>
    /// <param name="blob">The compressed form the export is read from; null when it came plain.</param>
    /// <param name="damaged">Says whether the compressed form could not be read on; null when the export came plain.</param>
    /// <param name="expectations">What the line is held to.</param>
    /// <param name="limits">How much is taken before a refusal.</param>
    /// <returns>What the first line says, or why it is not the meta line asked for.</returns>
    public static ProofExportMetaData Look(ProofExportBytes export, ProofExportBytes? blob, Func<bool>? damaged, ProofExportExpectations expectations, ProofExportLimits limits)
    {
        var lines = new ProofExportLines(export, limits.MaxLineBytes);
        if (lines.Next(out var line) && !(lines.Cut && Stopped(export, blob, damaged)))
            return ProofExportMetaLine.Read(line, expectations, limits.MaxJsonDepth);

        if (lines.TooLong)
            return new ProofExportMetaData { Verdict = ProofExportCodes.LINE_TOO_LONG, Reason = $"the first line has more than {limits.MaxLineBytes} bytes" };

        var refusal = new ProofExportRefusal();
        End(export, blob, damaged, lines, null, 0, limits, refusal);
        return new ProofExportMetaData { Verdict = refusal.Code ?? ProofExportCodes.META_INVALID, Reason = refusal.Reason };
    }

    #endregion

    #region Tools

    private static bool Meta(ReadOnlySpan<byte> line, ProofExportExpectations expectations, ProofExportLimits limits, ProofExportRefusal refusal)
    {
        var meta = ProofExportMetaLine.Read(line, expectations, limits.MaxJsonDepth);
        return meta.IsAccepted || refusal.Set(meta.Verdict, meta.Reason);
    }

    /// <summary>Whether the stream was stopped before its end: at a ceiling, or where the compressed form could not be read on.</summary>
    private static bool Stopped(ProofExportBytes export, ProofExportBytes? blob, Func<bool>? damaged)
    {
        return export.Over || blob is { Over: true } || damaged != null && damaged();
    }

    /// <summary>
    /// The rules of the export as a whole, once no line is left: it was read to its end (within
    /// its ceilings, and through a compressed form that could be decompressed), it is not empty,
    /// its last line ends with a line feed, it declares the expected theorems.
    /// </summary>
    private static bool End(ProofExportBytes export, ProofExportBytes? blob, Func<bool>? damaged, ProofExportLines lines, ProofExportTheorems? theorems, long count,
        ProofExportLimits limits, ProofExportRefusal refusal)
    {
        if (export.Over)
            return refusal.Set(ProofExportCodes.TOO_LARGE, $"more than {limits.MaxBytes} bytes");

        if (blob is { Over: true })
            return refusal.Set(ProofExportCodes.TOO_LARGE, $"the compressed form has more than {blob.Count} bytes");

        if (damaged != null && damaged())
            return refusal.Set(ProofExportCodes.COMPRESSION_INVALID,
                $"the compressed form is not zstd, is damaged, ends inside a frame, or needs a window above 2^{ProofExportLimits.ZSTD_WINDOW_LOG} bytes");

        if (count == 0)
            return refusal.Set(ProofExportCodes.META_INVALID, "the export is empty");

        if (lines.Cut)
            return refusal.Set(ProofExportCodes.JSON_INVALID, "the last line does not end with a line feed: the export is cut short");

        if (theorems == null)
            return true;

        if (theorems.Unusable != null)
            return refusal.Set(ProofExportCodes.THEOREM_MISSING, theorems.Unusable);

        var missing = theorems.FirstMissing();
        return missing < 0 || refusal.Set(ProofExportCodes.THEOREM_MISSING,
            $"expected theorem {missing + 1}, '{ProofExportText.Token(theorems.Name(missing))}', is not declared as a theorem");
    }

    private static ProofExportCheckData Accepted(ProofExportBook book, ProofExportLines lines, long count)
    {
        return new ProofExportCheckData
        {
            Verdict = ProofExportCodes.ACCEPTED,
            Lines = count,
            Names = book.Names,
            Levels = book.Levels,
            Expressions = book.Expressions,
            Constants = book.Constants,
            Theorems = book.Theorems,
            LongestLine = lines.Longest,
            LargestLiteralDigits = book.LargestLiteralDigits,
            DeepestTerm = book.DeepestTerm,
            DuplicatesChecked = book.Entries.Checked,
            DuplicatesSkippedReason = book.Entries.SkippedReason,
            AxiomsUsed = book.Axioms.Used()
        };
    }

    /// <summary>
    /// Gives the verdict its digests: of every stream that was read to its end. A refused export
    /// that came plain is read on for its digest, since that costs no more than hashing; one that
    /// came compressed is not decompressed any further, and only its compressed form is read on.
    /// </summary>
    private static void Digests(ProofExportCheckData verdict, ProofExportBytes export, ProofExportBytes? blob, Func<bool>? damaged)
    {
        if (blob == null)
            export.Drain();

        if (export.Ended && !Stopped(export, blob, damaged))
        {
            verdict.Sha256 = export.Digest();
            verdict.Bytes = export.Count;
        }

        if (blob == null)
            return;

        blob.Drain();
        if (!blob.Ended)
            return;

        verdict.BlobSha256 = blob.Digest();
        verdict.BlobBytes = blob.Count;
    }

    #endregion
}
