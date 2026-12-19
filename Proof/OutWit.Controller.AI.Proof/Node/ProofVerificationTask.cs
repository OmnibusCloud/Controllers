using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// One copy of a verification of the full stage on a node (<c>Proof.Compare</c>, <c>Proof.Kernel</c>),
/// from its package to its result. In this order, so that nothing is fetched or started in vain: the
/// package is held to the rules; the machine is asked whether it holds the cap now (on Windows with
/// the floor of its commit kept free) and has the disk; the export's blob (and the challenge's export's)
/// is fetched through the node's blob gate; then, in the package's turn, the toolchain and the
/// controller's <c>which</c> are made ready, the blob is held to the package and pre-checked, the export
/// is written into the job's folder, the program takes its share of the machine and runs under the caps
/// around its whole tree. A refusal of the input ends the copy before any program starts; a package the
/// node does not work on comes back with the code and fixed words of why; a cancelled one gives nothing.
/// </summary>
internal sealed class ProofVerificationTask
{
    #region Constants

    /// <summary>The free disk a verification needs beside its exports: the programs' own files.</summary>
    public const long LEAST_DISK_BESIDE = 256L << 20;

    /// <summary>How often the program's phase is told while it runs.</summary>
    private static readonly TimeSpan PHASE_EVERY = TimeSpan.FromSeconds(5);

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the task.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="logger">The node's log.</param>
    public ProofVerificationTask(ProofNode node, IWitBlobService blobs, ILogger logger)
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
    /// <param name="verification"><c>compare</c> or <c>kernel</c>: what the activity makes.</param>
    /// <param name="package">The package.</param>
    /// <param name="folder">A folder of its own, which the caller removes.</param>
    /// <param name="progress">What the machine's user sees.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The copy's result, or why the node does not work on the package.</returns>
    /// <exception cref="OperationCanceledException">The job was cancelled; nothing of the copy runs any more.</exception>
    public async Task<ProofVerificationResultData> RunAsync(string verification, ProofVerificationPackageData package, string folder, ProofReplayProgress progress, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(progress);

        try
        {
            var result = await WorkAsync(verification, package, folder, progress, token).ConfigureAwait(false);
            progress.Done();
            return result;
        }
        catch (ProofPackageException refused)
        {
            token.ThrowIfCancellationRequested();
            Logger.LogWarning("Proof: this node does not work on a package of {Verification}: {Code}: {Reason}", verification, refused.Code, refused.Message);
            return ProofReplayCopy.Fault(verification, package.Ticket, refused);
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception) && ProofProfileException.Files("", exception).Fault == ProofProfileFault.Disk)
        {
            Logger.LogError(exception, "Proof: the disk is full");
            return ProofReplayCopy.Fault(verification, package.Ticket, ProofNodeFaults.Disk());
        }
    }

    #endregion

    #region Tools

    private async Task<ProofVerificationResultData> WorkAsync(string verification, ProofVerificationPackageData package, string folder, ProofReplayProgress progress, CancellationToken token)
    {
        ProofReplayPackageRules.EnsureAcceptable(package, verification);
        var compare = verification == ProofResultWords.COMPARE;
        EnsureMachine(package.Caps.MemoryBytes);
        if (Node.Free(folder) is >= 0 and var free && free < package.ExportBytes + (compare ? package.ChallengeExportBytes : 0) + LEAST_DISK_BESIDE)
            throw ProofNodeFaults.Disk();

        progress.Fetching(package.ExportBlobBytes);
        var blob = await ProofPackageTransfer.DownloadAsync(Blobs, package.ExportBlobId, package.ExportBlobBytes, "an export", Logger, token, Node.Retries).ConfigureAwait(false);
        var challenge = compare
            ? await ProofPackageTransfer.DownloadAsync(Blobs, package.ChallengeExportBlobId, package.ChallengeExportBytes, "a challenge's export", Logger, token, Node.Retries).ConfigureAwait(false)
            : null;

        using (await Node.TurnAsync(token).ConfigureAwait(false))
        {
            using var profile = await Node.PrepareAsync(ProofProfileUse.Confirm, progress, Logger, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (!profile.IsReady)
                throw ProofNodeFaults.Of(profile, ProofProfileUse.Confirm);

            // On a thread of its own: it reads gigabytes and waits for a program.
            return await Task.Factory.StartNew(() => Verify(package, profile.Setup!, blob, challenge, folder, progress, token), CancellationToken.None, TaskCreationOptions.LongRunning,
                TaskScheduler.Default).ConfigureAwait(false);
        }
    }

    private ProofVerificationResultData Verify(ProofVerificationPackageData package, ProofLeanSetup setup, string blob, string? challengeBlob, string folder, ProofReplayProgress progress,
        CancellationToken token)
    {
        var clock = Stopwatch.StartNew();
        var (precheck, refusal) = ProofReplayInputs.Check(blob, package, done => progress.Checking(done, package.ExportBlobBytes), token);
        Logger.LogInformation("Proof: {Verification}: the pre-check of {Bytes} bytes said {Verdict}{Refusal} in {Seconds:F1} s", package.Verification, package.ExportBytes,
            precheck.Verdict, refusal.Length > 0 ? ", " + refusal : "", clock.Elapsed.TotalSeconds);
        if (!precheck.IsAccepted || refusal.Length > 0)
            return ProofReplayCopy.Refused(package, precheck, refusal);

        // The pre-check's table of entries is the most this process held: it is given back before the program takes its share.
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        var written = Stopwatch.StartNew();
        var export = ProofReplayInputs.Export(blob, package, folder, done => progress.Writing(done, package.ExportBytes), token);
        Logger.LogInformation("Proof: {Verification}: the export of {Bytes} bytes written and held to its digest in {Seconds:F1} s", package.Verification, package.ExportBytes,
            written.Elapsed.TotalSeconds);
        var (challenge, challengeSha256) = challengeBlob != null ? ProofReplayInputs.Challenge(challengeBlob, package, folder, token) : ("", null);

        using var share = Node.Admission.Enter(package.Caps.MemoryBytes, token);
        if (!share.IsAdmitted)
        {
            token.ThrowIfCancellationRequested();
            Logger.LogWarning("Proof: {Verification}: {Reason}", package.Verification, share.Reason);
            throw ProofNodeFaults.Memory();
        }

        var means = Node.Means();
        if (means.Problem() is { Length: > 0 } problem)
            Logger.LogInformation("Proof: {Verification} runs with sandbox {Sandbox}: {Problem}; the probes said: {Said}", package.Verification, means.Sandbox, problem,
                string.Join(" | ", ProofReplayProbe.LastSaid()));
        var policy = ProofConfirmPolicy.Of(package.PermittedAxioms ?? [], package.AllowNative);
        var compare = package.Verification == ProofResultWords.COMPARE;
        var phase = compare ? "the comparator judges the export" : "nanoda checks the export";
        var wall = TimeSpan.FromSeconds(package.Caps.WallSeconds);
        var running = Stopwatch.StartNew();
        ProofReplayRun run;
        using (new Timer(_ => progress.Running(phase, running.Elapsed, wall), null, TimeSpan.Zero, PHASE_EVERY))
        {
            run = compare
                ? ProofCompareRun.Run(means, Comparing(setup), folder, challenge, export, package.Theorems, policy, package.Caps, token)
                : ProofKernelRun.Run(means, setup, folder, export, policy, package.Caps, Node.KernelProgram, token);
        }

        token.ThrowIfCancellationRequested();
        Logger.LogInformation("Proof: {Verification}: {Execution}, {Outcome} in {Seconds:F1} s, the tree's peak {Peak} bytes, sandbox {Sandbox}", package.Verification, run.Execution,
            run.Outcome, run.Process.Seconds, run.Process.PeakMemory, run.Sandbox);
        return ProofReplayCopy.Ran(package, precheck, challengeSha256, run, ProofCheckRoots.For(setup, folder, folder));
    }

    /// <summary>The toolchain with the comparator the node runs: the toolchain's lake, or what stands in for it.</summary>
    private ProofLeanSetup Comparing(ProofLeanSetup setup)
    {
        return Node.ComparatorProgram is not { Count: > 0 } program
            ? setup
            : new ProofLeanSetup { Root = setup.Root, SearchPath = setup.SearchPath, Tools = setup.Tools, Comparator = program[0], ComparatorArguments = [.. program.Skip(1)] };
    }

    /// <summary>
    /// Asks the machine whether it holds the cap now, before anything is fetched. While work of the
    /// controller's runs, a machine that is merely full now is let wait: that work gives its memory back.
    /// </summary>
    private void EnsureMachine(long cap)
    {
        var (holds, reason) = ProofReplayMachine.Holds(Node.Admission, Node.Machine(), cap);
        if (holds)
            return;

        Logger.LogWarning("Proof: {Reason}", reason);
        throw ProofNodeFaults.Memory();
    }

    #endregion

    #region Properties

    private ProofNode Node { get; }

    private IWitBlobService Blobs { get; }

    private ILogger Logger { get; }

    #endregion
}
