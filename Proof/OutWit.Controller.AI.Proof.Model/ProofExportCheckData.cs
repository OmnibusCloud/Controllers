using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// What the structural pre-check made of an export: its verdict, and what it read. Two machines
/// that read the same bytes under the same expectations and limits give the same object, member
/// for member: nothing in it depends on the machine, the time or how the bytes arrived.
/// <para>
/// The counts describe an accepted export. A refusal carries the code of the first rule the
/// export broke, the line it broke it on and a sentence, and no counts: they are all 0, and the
/// axioms used are null.
/// </para>
/// <para>
/// A digest is there when the bytes it is of were read to their end: always for an accepted
/// export; for a refused one whenever the pre-check could read on without decompressing (the
/// compressed form always, the export itself when it came plain).
/// </para>
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence: MemoryPack throws on a payload of more members than its
// reader knows, so appending a member is no compatible change on its own.
public sealed partial class ProofExportCheckData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members.</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members (the type has none).</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofExportCheckData other)
            return false;

        return Verdict.Is(other.Verdict)
               && Line.Is(other.Line)
               && Reason.Is(other.Reason)
               && Sha256.Is(other.Sha256)
               && Bytes.Is(other.Bytes)
               && BlobSha256.Is(other.BlobSha256)
               && BlobBytes.Is(other.BlobBytes)
               && Lines.Is(other.Lines)
               && Names.Is(other.Names)
               && Levels.Is(other.Levels)
               && Expressions.Is(other.Expressions)
               && Constants.Is(other.Constants)
               && Theorems.Is(other.Theorems)
               && LongestLine.Is(other.LongestLine)
               && LargestLiteralDigits.Is(other.LargestLiteralDigits)
               && DeepestTerm.Is(other.DeepestTerm)
               && DuplicatesChecked.Is(other.DuplicatesChecked)
               && DuplicatesSkippedReason.Is(other.DuplicatesSkippedReason)
               && AxiomsUsed.Is(other.AxiomsUsed);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofExportCheckData Clone()
    {
        return new ProofExportCheckData
        {
            Verdict = Verdict,
            Line = Line,
            Reason = Reason,
            Sha256 = Sha256,
            Bytes = Bytes,
            BlobSha256 = BlobSha256,
            BlobBytes = BlobBytes,
            Lines = Lines,
            Names = Names,
            Levels = Levels,
            Expressions = Expressions,
            Constants = Constants,
            Theorems = Theorems,
            LongestLine = LongestLine,
            LargestLiteralDigits = LargestLiteralDigits,
            DeepestTerm = DeepestTerm,
            DuplicatesChecked = DuplicatesChecked,
            DuplicatesSkippedReason = DuplicatesSkippedReason,
            AxiomsUsed = AxiomsUsed == null ? null : [.. AxiomsUsed]
        };
    }

    #endregion

    #region Properties

    /// <summary>
    /// <see cref="ProofExportCodes.ACCEPTED"/>, or the code of the refusal (one of
    /// <see cref="ProofExportCodes.All"/>). Empty on an object nothing has filled: never a verdict.
    /// </summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Verdict { get; set; } = "";

    /// <summary>
    /// The line the refusal is about (the first line is 1); 0 when the export was accepted, or
    /// when the refusal is about the export as a whole and not about one of its lines.
    /// </summary>
    [ToString]
    [MemoryPackOrder(1)]
    public long Line { get; set; }

    /// <summary>
    /// What is wrong, in a sentence; empty when the export was accepted. Of the export it holds
    /// numbers and at most one name or token cut to 64 characters.
    /// </summary>
    [MemoryPackOrder(2)]
    public string Reason { get; set; } = "";

    /// <summary>The SHA-256 of the export, decompressed, as 64 lower-case hexadecimal digits; empty when its bytes were not read to their end.</summary>
    [MemoryPackOrder(3)]
    public string Sha256 { get; set; } = "";

    /// <summary>The size of the export, decompressed, in bytes; 0 when its bytes were not read to their end.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public long Bytes { get; set; }

    /// <summary>The SHA-256 of the compressed form; empty when the export came plain, or when the compressed form was not read to its end.</summary>
    [MemoryPackOrder(5)]
    public string BlobSha256 { get; set; } = "";

    /// <summary>The size of the compressed form in bytes; 0 when the export came plain, or when the compressed form was not read to its end.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public long BlobBytes { get; set; }

    /// <summary>The lines of the export, the meta line counted.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public long Lines { get; set; }

    /// <summary>The names the export binds, and the anonymous name every export starts with.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public long Names { get; set; }

    /// <summary>The universe levels the export binds, and the level zero every export starts with.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public long Levels { get; set; }

    /// <summary>The expressions the export binds.</summary>
    [ToString]
    [MemoryPackOrder(10)]
    public long Expressions { get; set; }

    /// <summary>
    /// The constants the export declares: axioms, definitions, theorems, opaque constants and the
    /// constants of the quotient, and of every inductive block its types, its constructors and
    /// its recursors, each counted.
    /// </summary>
    [ToString]
    [MemoryPackOrder(11)]
    public long Constants { get; set; }

    /// <summary>The theorems among the constants.</summary>
    [ToString]
    [MemoryPackOrder(12)]
    public long Theorems { get; set; }

    /// <summary>The longest line, in bytes without its line break.</summary>
    [ToString]
    [MemoryPackOrder(13)]
    public int LongestLine { get; set; }

    /// <summary>The digits of the largest number literal; 0 when the export has none.</summary>
    [ToString]
    [MemoryPackOrder(14)]
    public int LargestLiteralDigits { get; set; }

    /// <summary>The deepest term: the longest chain of expressions, one inside the other; 0 when the export has no expression.</summary>
    [ToString]
    [MemoryPackOrder(15)]
    public int DeepestTerm { get; set; }

    /// <summary>
    /// Whether the repeated-entry rule ran over the whole export. False when the export has more
    /// entries than the rule covers, or needed more of the rule's table than its stated size
    /// gave it: the export was then accepted without that rule.
    /// </summary>
    [ToString]
    [MemoryPackOrder(16)]
    public bool DuplicatesChecked { get; set; }

    /// <summary>
    /// Why the repeated-entry rule was left out: <c>entries_over_limit</c>, <c>table_full</c> or
    /// <c>probe_limit</c> (<see cref="ProofRunWords.DUPLICATES_SKIPPED_REASONS"/>); null when the
    /// rule ran over the whole export.
    /// </summary>
    [ToString]
    [MemoryPackOrder(17)]
    public string? DuplicatesSkippedReason { get; set; }

    /// <summary>
    /// The axioms the export uses, by name in ordinal order: each axiom it declares that a constant
    /// expression of it refers to, as the comparator's <c>usedAxioms</c> has them (the union of what
    /// every constant of the export uses); empty when it uses none, null when the export was refused (and
    /// from a sender of a layout without them). At most 1,024 names, each cut to 1,000 characters.
    /// </summary>
    [MemoryPackOrder(18)]
    public List<string>? AxiomsUsed { get; set; }

    /// <summary>Whether the export broke no rule.</summary>
    [MemoryPackIgnore]
    public bool IsAccepted => Verdict == ProofExportCodes.ACCEPTED;

    #endregion
}
