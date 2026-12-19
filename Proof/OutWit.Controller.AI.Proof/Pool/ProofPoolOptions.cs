using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// How a run of the pool goes: how many pooled processes at once, where they work, when a pooled
/// process is recycled, and its caps.
/// <para>
/// The recycling rule. A pooled process keeps what every item it answered left behind (the
/// read-eval-print loop keeps each command's state for the life of the process), so its own
/// memory grows: on Linux from 0.32 GiB after the import to 1.0-1.8 GiB over 120-175 items, 4-7
/// MiB an item; on Windows its commit from 8.3 GiB to 10.1-11.2 GiB over 170-240 items, 8-14 MiB
/// an item; on macOS 9 MiB an item. A process is ended between two items, and the next item
/// starts a new one, after <see cref="RecycleItems"/> items (150, the middle of 100-200) or as
/// soon as its own memory is <see cref="RecycleGrowth"/> (1 GiB) above what it held after the
/// import, whichever comes first: heavy proofs make a process grow faster, and then the memory
/// decides before the count. A new process imports the profile again (2-5 s on Linux, 6-8 s on
/// Windows), a few percent of a process's time at most. A pooled process is thus ended once it is
/// 1 GiB above its import, and the degree counts each process with that growth
/// (<see cref="OutWit.Controller.AI.Proof.Degree.ProofDegree"/>).
/// </para>
/// </summary>
internal sealed class ProofPoolOptions
{
    #region Constants

    /// <summary>After how many items a pooled process is recycled.</summary>
    public const int DEFAULT_RECYCLE_ITEMS = 150;

    /// <summary>How far above its import a pooled process's own memory may grow before it is recycled, in bytes: 1 GiB.</summary>
    public const long DEFAULT_RECYCLE_GROWTH = 1L << 30;

    /// <summary>How many imports in a row may fail before a slot of the pool runs every further item it takes in a fresh process.</summary>
    public const int DEFAULT_IMPORT_ATTEMPTS = 2;

    /// <summary>
    /// The wall-clock cap of a process's import of the profile, a pooled one's and a fresh one's
    /// (<see cref="ProofLeanItem.ImportCap"/>). An import takes 2-8 s on Linux and Windows where the
    /// profile's files are in memory, 2-4 minutes on a Mac that holds the profile only by paging, and the
    /// slowest seen took 314 s: ten at once on a Windows machine with 64 GB, the first after the profile
    /// was unpacked, from a volume that reads slowly. That machine was sound, so the cap is not to come
    /// near that figure.
    /// </summary>
    public static readonly TimeSpan DEFAULT_IMPORT_CAP = TimeSpan.FromMinutes(10);

    #endregion

    #region Properties

    /// <summary>How many pooled processes run at once: at least 1 (the degree a machine's figures give).</summary>
    public required int Degree { get; init; }

    /// <summary>The folder the pool works in: each pooled process has a folder of its own under it, removed when the process ends.</summary>
    public required string Folder { get; init; }

    /// <summary>After how many items a pooled process is recycled; at least 1.</summary>
    public int RecycleItems { get; init; } = DEFAULT_RECYCLE_ITEMS;

    /// <summary>How far above its import a pooled process's own memory may grow before it is recycled, in bytes; 0: no bound.</summary>
    public long RecycleGrowth { get; init; } = DEFAULT_RECYCLE_GROWTH;

    /// <summary>
    /// The memory cap of each pooled process's tree, in bytes, as the process runner holds it (the
    /// commit of the tree on Windows, its sampled resident memory on Linux and macOS); 0: none. An
    /// item run in a fresh process after its pooled turn failed runs under it too.
    /// </summary>
    public long MemoryCap { get; init; }

    /// <summary>The wall-clock cap of a pooled process's import.</summary>
    public TimeSpan ImportCap { get; init; } = DEFAULT_IMPORT_CAP;

    /// <summary>How many imports in a row may fail before a slot runs every further item it takes in a fresh process.</summary>
    public int ImportAttempts { get; init; } = DEFAULT_IMPORT_ATTEMPTS;

    /// <summary>
    /// The admission every process of the run takes its share of the machine from, a pooled one
    /// and a fresh one alike: a place of the pool waits for a share before it starts a process.
    /// </summary>
    public ProofDegreeAdmission Admission { get; init; } = ProofDegreeAdmission.Shared;

    /// <summary>The fresh path; null: <see cref="ProofLeanRun.Check"/> with the pool's toolchain and admission, once more when the machine ended it.</summary>
    public Func<ProofLeanItem, CancellationToken, ProofCheckResult>? Fresh { get; init; }

    /// <summary>What hears how the run goes; null: nothing.</summary>
    public IProofPoolProgress? Progress { get; init; }

    #endregion
}
