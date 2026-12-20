using System.Reflection;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Data.Utils;

namespace OutWit.Controller.AI.Proof.Diagnostics;

/// <summary>
/// What the controller states in the capabilities document beside the model's own words and limits
/// (<see cref="ProofCapabilitiesWriter"/>): its versions, the pinned profile, the kernel it runs, the rule of
/// a replay's caps, and the least memory a machine must report for each activity, read from the activities
/// themselves.
/// </summary>
internal static class ProofCapabilities
{
    #region Constants

    private const long MEBIBYTE = 1L << 20;
    private const long GIBIBYTE = 1L << 30;

    /// <summary>2.45 GiB, rounded up: the comparator's memory a gigabyte of the two exports it reads.</summary>
    private const long COMPARE_BYTES_PER_GB = 2_630_667_469;

    /// <summary>2.84 GiB, rounded up: the second kernel's memory a gigabyte of the export it reads.</summary>
    private const long KERNEL_BYTES_PER_GB = 3_049_426_781;

    /// <summary>The comparator checks a candidate's export with Lean's kernel on one thread.</summary>
    private const int COMPARATOR_THREADS = 1;

    /// <summary>The activities a machine is sent by what it reports of its memory.</summary>
    private static readonly IReadOnlyList<Type> ACTIVITIES =
    [
        typeof(WitActivityProofCheckBatch), typeof(WitActivityProofChallengeExport), typeof(WitActivityProofConfirmBatch), typeof(WitActivityProofPrepareProfile),
        typeof(WitActivityProofCompare), typeof(WitActivityProofKernel), typeof(WitActivityProofVerify),
        typeof(WitActivityProofMakeProfile), typeof(WitActivityProofExportCompiled), typeof(WitActivityProofReplayModules)
    ];

    #endregion

    #region Functions

    /// <summary>
    /// Says what the controller can do.
    /// </summary>
    /// <param name="pool">The pool in totals; null when the host cannot say.</param>
    /// <returns>What the document is written from.</returns>
    public static ProofCapabilitiesData Of(ProofPoolData? pool)
    {
        return new ProofCapabilitiesData
        {
            Controller = ControllerBuildInfo.VERSION,
            Model = ModelVersion,
            Profile = Profile,
            Kernels = [Kernel, Nanoda],
            Caps = Caps(),
            Nodes = [.. ACTIVITIES.Select(Need)],
            Pool = pool
        };
    }

    /// <summary>The kernel of a replay's fast stage: Lean's own, by the checker of the project's revision, one process a module.</summary>
    /// <param name="lean">The revision's Lean.</param>
    /// <returns>The kernel.</returns>
    public static ProofKernelData Checker(string lean)
    {
        return new ProofKernelData
        {
            Name = ProofDocumentWords.KERNEL_LEAN, Version = lean, Program = ProofDocumentWords.PROGRAM_LEANCHECKER, Verification = ProofResultWords.FAST, Threads = COMPARATOR_THREADS
        };
    }

    #endregion

    #region Tools

    /// <summary>
    /// The rule of a replay's caps: a tenth above the largest share of memory a gigabyte of export that was
    /// measured, with a floor for small exports; five minutes, and a quarter of an hour a gigabyte; and the
    /// commit a Windows machine keeps free.
    /// </summary>
    private static ProofCapsRuleData Caps()
    {
        return new ProofCapsRuleData
        {
            CompareFloorBytes = 3 * GIBIBYTE,
            CompareBytesPerGb = COMPARE_BYTES_PER_GB,
            KernelFloorBytes = 3 * GIBIBYTE / 2,
            KernelBytesPerGb = KERNEL_BYTES_PER_GB,
            WallBaseSeconds = 300,
            WallPerGbSeconds = 900,
            WindowsFreeCommitFloorBytes = 8 * GIBIBYTE
        };
    }

    private static ProofNodeNeedData Need(Type activity)
    {
        var resources = activity.GetCustomAttribute<RequiresResourcesAttribute>();
        return new ProofNodeNeedData { Activity = AttributeUtils.GetOperatorType<ActivityAttribute>(activity), MemoryBytes = (resources?.MinRamMb ?? 0) * MEBIBYTE };
    }

    #endregion

    #region Properties

    /// <summary>The pinned profile by its versions and its asset: what a lab needs to know it by.</summary>
    public static ProofProfileData Profile => new()
    {
        Id = ProofProfilePins.ID,
        Lean = new ProofProfileLeanData { Version = ProofProfilePins.LEAN_VERSION, Githash = ProofProfilePins.LEAN_GITHASH },
        Mathlib = new ProofProfileMathlibData { Commit = ProofProfilePins.MATHLIB_COMMIT, Tag = ProofProfilePins.MATHLIB_TAG },
        Asset = new ProofProfileAssetData { Url = ProofProfilePins.Library.Archive.Url, Sha256 = ProofProfilePins.Library.Archive.Sha256, Bytes = ProofProfilePins.Library.Archive.Bytes }
    };

    /// <summary>The kernel every check and every confirmation is made with, and a replay's <c>compare</c>: Lean's own.</summary>
    public static ProofKernelData Kernel => new()
    {
        Name = ProofDocumentWords.KERNEL_LEAN,
        Version = ProofProfilePins.LEAN_VERSION,
        Program = ProofDocumentWords.PROGRAM_COMPARATOR,
        Verification = ProofResultWords.COMPARE,
        Threads = COMPARATOR_THREADS
    };

    /// <summary>The second kernel of a replay's full stage: nanoda, alone in <c>kernel</c>, on its threads.</summary>
    public static ProofKernelData Nanoda => new()
    {
        Name = ProofDocumentWords.KERNEL_NANODA,
        Version = ProofKernelRun.VERSION,
        Program = ProofDocumentWords.PROGRAM_NANODA,
        Verification = ProofResultWords.KERNEL,
        Threads = ProofKernelRun.THREADS
    };

    /// <summary>The version of the model package this controller was built with.</summary>
    public static string ModelVersion
    {
        get
        {
            var assembly = typeof(ProofItemData).Assembly;
            var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? assembly.GetName().Version?.ToString(3) ?? "";
            return version.Split('+')[0];
        }
    }

    #endregion
}
