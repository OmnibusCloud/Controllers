using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// One package of the compiled form on a node, from its reference to its answer. In this order, so that nothing is
/// fetched in vain: the package is held to the rules; the machine is asked whether it can hold a process of the
/// revision's library at all; the profile's document, the manifest's modules and the archive are fetched and held to
/// the package; then, in the package's turn, the revision's profile is made ready (or found held), the archive is
/// unpacked into the package's folder taking only the files the manifest lists, each held to its digest before Lean
/// reads it, and the work is done. A package the node does not work on comes back with the code and the fixed words
/// of why; an archive that is not what its manifest lists is a refusal the copy returns, no program having run; a
/// cancelled package gives nothing.
/// </summary>
/// <typeparam name="TResult">What the activity returns.</typeparam>
internal abstract class ProofCompiledTask<TResult> where TResult : class
{
    #region Constants

    /// <summary>The wall-clock cap of a copy when its package names none.</summary>
    public static readonly TimeSpan DEFAULT_WALL_CAP = TimeSpan.FromHours(4);

    /// <summary>The folder of the project's unpacked files, in the package's.</summary>
    private const string FILES = "files";

    /// <summary>How many times the archive's size a package's folder needs free before the archive is fetched: the archive and its files, three times as large in the projects that were measured.</summary>
    private const int DISK_RATIO = 4;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the task.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="logger">The node's log.</param>
    protected ProofCompiledTask(ProofNode node, IWitBlobService blobs, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(blobs);
        ArgumentNullException.ThrowIfNull(logger);

        Node = node;
        Blobs = blobs;
        Logger = logger;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Works on a package.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="folder">A folder of its own, which the caller removes.</param>
    /// <param name="progress">The share's picture; null: nobody's.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The answer, or why the node does not work on the package.</returns>
    /// <exception cref="OperationCanceledException">The job was cancelled; nothing of the package runs any more.</exception>
    public async Task<TResult> RunAsync(ProofCompiledPackageData package, string folder, ProofNodeProgress? progress, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(package);

        try
        {
            ProofCompiledRules.Ensure(package, Verification);
            EnsureMachine();
            EnsureDisk(folder, package.ArchiveBytes * DISK_RATIO);
            var inputs = await ProofCompiledInputs.FetchAsync(package, Blobs, Logger, Node.Retries, token).ConfigureAwait(false);
            // Were files of too long a path unpacked, Lean would not find their modules: a refusal of the project, load_error.
            ProofNodeFaults.EnsureDepth(Path.Combine(folder, FILES), inputs.Files.Paths.Max(path => path.Length), ProofResultWords.PACKAGE_UNREADABLE, Logger);
            await FetchAsync(package, folder, token).ConfigureAwait(false);
            using (await Node.TurnAsync(token).ConfigureAwait(false))
            {
                using var profile = await Node.PrepareAsync(inputs.Replay, progress, Logger, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (!profile.IsReady)
                    throw ProofNodeFaults.Of(profile, ProofProfileUse.Compiled);

                progress?.Prepared();
                EnsureDisk(folder, package.ArchiveBytes * DISK_RATIO);

                var run = new ProofCompiledRun
                {
                    Package = package,
                    Inputs = inputs,
                    Revision = profile.Setup!,
                    Checker = profile.Checker!,
                    Files = Path.Combine(folder, FILES),
                    Folder = folder,
                    MemoryCap = package.Caps?.MemoryBytes ?? 0,
                    WallCap = package.Caps is { WallSeconds: > 0 } caps ? TimeSpan.FromSeconds(caps.WallSeconds) : DEFAULT_WALL_CAP,
                    Steps = [],
                    Progress = progress,
                    Means = OperatingSystem.IsLinux() ? Node.Means() : null
                };

                // On a thread of its own: it waits for programs.
                return await Task.Factory.StartNew(() => Unpacked(run, token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).ConfigureAwait(false);
            }
        }
        catch (ProofPackageException refused)
        {
            token.ThrowIfCancellationRequested();
            Logger.LogWarning("Proof: this node does not work on a package of the compiled form: {Code}: {Reason}", refused.Code, refused.Message);
            return Fault(package, refused);
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception) && ProofProfileException.Files("", exception).Fault == ProofProfileFault.Disk)
        {
            Logger.LogError(exception, "Proof: the disk is full");
            return Fault(package, ProofNodeFaults.Disk());
        }
    }

    /// <summary>What the activity makes of the unpacked files.</summary>
    /// <param name="run">The package at work.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="ProofPackageException">The node could not work on the package after all.</exception>
    protected abstract TResult Work(ProofCompiledRun run, CancellationToken token);

    /// <summary>The answer of an archive that is not what its manifest lists: no program ran.</summary>
    /// <param name="run">The package at work.</param>
    /// <param name="refusal">The refusal.</param>
    /// <returns>The answer.</returns>
    protected abstract TResult Refused(ProofCompiledRun run, ProofCompiledRefusal refusal);

    /// <summary>The answer of a package the node does not work on.</summary>
    /// <param name="package">The package.</param>
    /// <param name="refused">Why.</param>
    /// <returns>The answer.</returns>
    protected abstract TResult Fault(ProofCompiledPackageData package, ProofPackageException refused);

    /// <summary>The disk the work on the unpacked files needs beside them, asked for before any program runs.</summary>
    /// <param name="bytes">The files' bytes.</param>
    /// <returns>The bytes; 0: next to nothing.</returns>
    protected virtual long DiskOf(long bytes)
    {
        return 0;
    }

    /// <summary>Fetches what the activity needs beside the inputs every package has, before the package's turn.</summary>
    /// <param name="package">The package.</param>
    /// <param name="folder">The package's folder.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>A task that ends when it is fetched.</returns>
    /// <exception cref="ProofPackageException">It is not what the package names, or could not be fetched.</exception>
    protected virtual Task FetchAsync(ProofCompiledPackageData package, string folder, CancellationToken token)
    {
        return Task.CompletedTask;
    }

    #endregion

    #region Tools

    /// <summary>Unpacks the archive, then works on the files; an archive that is refused ends the copy with its refusal.</summary>
    private TResult Unpacked(ProofCompiledRun run, CancellationToken token)
    {
        Directory.CreateDirectory(run.Files);
        var clock = Stopwatch.StartNew();
        try
        {
            // A module the revision already holds would be loaded from there: refused before any program runs.
            ProofCompiledHeldModules.Ensure(run.Inputs.Files, run.Revision);
            var (files, bytes) = ProofCompiledArchive.Unpack(run.Inputs.Archive, run.Inputs.Files, run.Files, token);
            Logger.LogInformation("Proof: the compiled files unpacked: {Files} files, {Bytes} bytes, {Seconds:F1} s", files, bytes, clock.Elapsed.TotalSeconds);
            EnsureDisk(run.Folder, DiskOf(bytes));
        }
        catch (ProofCompiledRefusal refusal)
        {
            Logger.LogWarning("Proof: the compiled files are refused: {Code}: {Reason}", refusal.Code, refusal.Message);
            run.Steps.Add(new ProofCompiledStepData { Step = ProofCompiledWords.STEP_UNPACK, Seconds = clock.Elapsed.TotalSeconds });
            return Refused(run, refusal);
        }

        run.Steps.Add(new ProofCompiledStepData { Step = ProofCompiledWords.STEP_UNPACK, Seconds = clock.Elapsed.TotalSeconds });
        return Work(run, token);
    }

    /// <summary>Holds the disk of the package's folder to what the work needs of it.</summary>
    private void EnsureDisk(string folder, long needed)
    {
        if (Node.Free(folder) is not (>= 0 and var free) || free >= needed)
            return;

        Logger.LogWarning("Proof: {Free} bytes are free where a package of the compiled form needs {Needed}", free, needed);
        throw ProofNodeFaults.Disk();
    }

    /// <summary>
    /// Asks the machine whether it holds a process of the revision's library, before anything is fetched. While work of
    /// the controller's runs, a machine that is merely full now is let wait: that work gives its memory back.
    /// </summary>
    private void EnsureMachine()
    {
        var answer = Node.Admission.Ask();
        if (answer.Degree > 0 || (answer.Limit != ProofDegreeLimit.Machine && Node.Admission.Held > 0))
            return;

        Logger.LogWarning("Proof: {Reason}", answer.Reason);
        throw ProofNodeFaults.Memory();
    }

    #endregion

    #region Properties

    /// <summary>The verification the activity makes: <c>export_compiled</c> or <c>fast</c>.</summary>
    protected abstract string Verification { get; }

    /// <summary>The node.</summary>
    protected ProofNode Node { get; }

    /// <summary>The host's blobs.</summary>
    protected IWitBlobService Blobs { get; }

    /// <summary>The node's log.</summary>
    protected ILogger Logger { get; }

    #endregion
}
