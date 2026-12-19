using MemoryPack;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// Writes the records of a fan-out: one for every entry that was asked, in the order of their index, the
/// answers to one in the order of their own bytes. The rows are read back from the spool one entry at a time.
/// </summary>
internal static class ProofIntakeRecords
{
    #region Functions

    /// <summary>
    /// Writes the records.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="fanOut">The fan-out.</param>
    /// <param name="packages">Its packages, with the answers taken.</param>
    /// <param name="asked">The entries asked, in any order.</param>
    /// <param name="spool">The rows.</param>
    /// <param name="cancellation">The job's cancellation.</param>
    /// <exception cref="InvalidOperationException">Two packages asked for one entry.</exception>
    /// <exception cref="IOException">The file could not be written, or the spool not read.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static void Write(string path, ProofFanOut fanOut, IReadOnlyList<ProofIntakePackage> packages, List<ProofIntakeRow> asked, ProofIntakeSpool spool, CancellationToken cancellation)
    {
        var answers = packages.SelectMany(package => package.Answers).SelectMany(answer => answer.Rows).ToList();
        asked.Sort((one, other) => one.Index.CompareTo(other.Index));
        answers.Sort((one, other) => one.Index.CompareTo(other.Index));
        var fates = packages.Select(package => package.Answers.Count < fanOut.Copies ? package.Fate() : "").ToList();

        using var writer = new ProofPackageWriter(path, ProofPackageKind.Records);
        var at = 0;
        for (var entry = 0; entry < asked.Count; entry++)
        {
            cancellation.ThrowIfCancellationRequested();

            if (entry > 0 && asked[entry].Index == asked[entry - 1].Index)
                throw new InvalidOperationException($"The packages of '{fanOut.Word}' ask for one entry twice.");

            var record = Record(asked[entry], spool);
            record.Package = asked[entry].Package;
            record.Fate = fates[asked[entry].Package];
            record.Surplus = packages[asked[entry].Package].Surplus;

            var images = new List<(byte[] Image, bool Bound)>();
            for (; at < answers.Count && answers[at].Index == record.Index; at++)
                images.Add((spool.Read(answers[at].Offset, answers[at].Length), answers[at].Bound));

            images.Sort(Compare);
            record.Copies = [.. images.Select(Copy)];
            writer.Add(record);
        }

        writer.Complete();
    }

    #endregion

    #region Tools

    private static ProofLedgerRecordData Record(ProofIntakeRow asked, ProofIntakeSpool spool)
    {
        return asked.Length == 0
            ? new ProofLedgerRecordData { Index = asked.Index }
            : MemoryPackSerializer.Deserialize<ProofLedgerRecordData>(spool.Read(asked.Offset, asked.Length)) ?? throw new InvalidDataException("the spool holds no record where one was kept");
    }

    private static ProofLedgerCopyData Copy((byte[] Image, bool Bound) row)
    {
        var copy = MemoryPackSerializer.Deserialize<ProofLedgerCopyData>(row.Image) ?? throw new InvalidDataException("the spool holds no row where one was kept");
        copy.Bound = row.Bound;
        return copy;
    }

    private static int Compare((byte[] Image, bool Bound) one, (byte[] Image, bool Bound) other)
    {
        var order = one.Image.AsSpan().SequenceCompareTo(other.Image);
        return order != 0 ? order : other.Bound.CompareTo(one.Bound);
    }

    #endregion
}
