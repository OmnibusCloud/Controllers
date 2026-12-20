using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// <c>Proof.ExportCompiled</c> on a node: the project's compiled files exported by the revision's exporter, the export
/// pre-checked and judged by the comparator's statement check alone (<see cref="ProofCompiledExport"/>), and, when the
/// pre-check accepted it, sent back packed as a blob with its identity. The challenge's export is fetched before the
/// package's turn and held to its record: its blob, its size and its SHA-256 after unpacking.
/// </summary>
internal sealed class ProofCompiledTaskExport : ProofCompiledTask<ProofCompiledExportData>
{
    #region Constants

    private const string CHALLENGE = "challenge.ndjson";

    /// <summary>The least disk an export and its packed form are given: PFR's took 0.55 GB, for 0.09 GB of files.</summary>
    private const long LEAST_DISK = 1L << 30;

    /// <summary>How many times the files' size an export and its packed form take of a large project, as measured on the shorter RH/GRH formalization.</summary>
    private const double DISK_RATIO = 2.25;

    #endregion

    #region Fields

    private string m_challenge = "";

    #endregion

    #region Constructors

    /// <summary>Makes the task.</summary>
    /// <param name="node">The node.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="logger">The node's log.</param>
    public ProofCompiledTaskExport(ProofNode node, IWitBlobService blobs, ILogger logger)
        : base(node, blobs, logger)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override async Task FetchAsync(ProofCompiledPackageData package, string folder, CancellationToken token)
    {
        var challenge = package.Challenge!;
        var packed = await ProofPackageTransfer.DownloadAsync(Blobs, challenge.BlobId, challenge.BlobBytes, "the challenge's export", Logger, token, Node.Retries).ConfigureAwait(false);
        ProofPackageRules.EnsureFile(packed, challenge.BlobBytes, challenge.BlobSha256, "the challenge's export's blob");
        m_challenge = Path.Combine(folder, CHALLENGE);
        ProofExportPacking.Unpack(packed, m_challenge, challenge.Bytes, token);
        if (!string.Equals(ProofPackageCodec.HashFile(m_challenge), challenge.Sha256, StringComparison.Ordinal))
            throw new ProofPackageException(ProofResultWords.PACKAGE_HASH_MISMATCH, "the challenge's export is not of the SHA-256 its record names");
    }

    /// <inheritdoc />
    protected override long DiskOf(long bytes)
    {
        return Math.Max(LEAST_DISK, (long)(bytes * DISK_RATIO));
    }

    /// <inheritdoc />
    protected override ProofCompiledExportData Work(ProofCompiledRun run, CancellationToken token)
    {
        var package = run.Package;
        var result = ProofCompiledExport.Run(new ProofCompiledExportRequest
        {
            Revision = run.Revision,
            Checker = run.Checker,
            Files = run.Files,
            Folder = Path.Combine(run.Folder, "export"),
            SolutionModule = package.SolutionModule,
            Theorems = package.Theorems,
            Policy = ProofConfirmPolicy.Of(package.PermittedAxioms, package.AllowNative),
            Lean = package.Lean,
            LeanGithash = package.LeanGithash,
            Challenge = m_challenge,
            ChallengeBytes = package.Challenge!.Bytes,
            MemoryCap = run.MemoryCap,
            ArchiveBytes = run.Package.ArchiveBytes,
            Means = run.Means,
            WallCap = run.Left()
        }, Node.Admission, token);
        token.ThrowIfCancellationRequested();
        run.Steps.AddRange(result.Steps.Select(step => new ProofCompiledStepData { Step = step.Step, Seconds = step.Seconds, PeakBytes = step.PeakBytes }));
        run.Progress?.Checked();

        var export = result.Precheck is { IsAccepted: true } && result.Path.Length > 0 ? Send(result, run, token) : null;
        Logger.LogInformation("Proof: compiled files exported: {Execution} {Refusal} {Bytes} bytes, statement check {Check}", result.Execution, result.Refusal, result.Bytes,
            result.Check?.Outcome ?? "not run");
        return new ProofCompiledExportData
        {
            Ticket = package.Ticket,
            Execution = result.Execution,
            Refusal = result.Refusal,
            Message = ProofCheckMessages.Cut(result.Message),
            Export = export,
            Precheck = result.Precheck,
            ChallengeSha256 = package.Challenge.Sha256,
            CheckOutcome = result.Check?.Outcome,
            CheckExecution = result.Check?.Execution,
            CheckMessage = result.Check is { Message.Length: > 0 } check ? ProofCheckMessages.Cut(check.Message) : null,
            AxiomsUsed = result.Check?.AxiomsUsed is { } axioms ? [.. axioms] : null,
            Steps = run.Steps,
            Seconds = run.Steps.Sum(step => step.Seconds),
            PeakBytes = run.Steps.Count == 0 ? null : run.Steps.Max(step => step.PeakBytes),
            Caps = package.Caps?.Clone(),
            Sandbox = result.Sandbox
        };
    }

    /// <inheritdoc />
    protected override ProofCompiledExportData Refused(ProofCompiledRun run, ProofCompiledRefusal refusal)
    {
        return new ProofCompiledExportData
        {
            Ticket = run.Package.Ticket,
            Execution = ProofResultWords.COMPLETED,
            Refusal = refusal.Code,
            Message = ProofCheckMessages.Cut(refusal.Message),
            ChallengeSha256 = run.Package.Challenge!.Sha256,
            Steps = run.Steps,
            Seconds = run.Steps.Sum(step => step.Seconds),
            Caps = run.Package.Caps?.Clone()
        };
    }

    /// <inheritdoc />
    protected override ProofCompiledExportData Fault(ProofCompiledPackageData package, ProofPackageException refused)
    {
        return new ProofCompiledExportData
        {
            Ticket = ProofTickets.IsWellFormed(package.Ticket) ? package.Ticket : "",
            FaultCode = refused.Code,
            FaultMessage = ProofCheckMessages.Cut(refused.Message)
        };
    }

    #endregion

    #region Tools

    /// <summary>Packs the export and sends it; its files are removed.</summary>
    private ProofExportBlobData Send(ProofCompiledExportResult result, ProofCompiledRun run, CancellationToken token)
    {
        var clock = Stopwatch.StartNew();
        var packed = result.Path + ".zst";
        var (bytes, sha256) = ProofExportPacking.Pack(result.Path, packed, token);
        ProofNodeFolders.RemoveFile(result.Path);
        var blobId = ProofPackageTransfer.UploadAsync(Blobs, packed, "an export of compiled files", Logger, token, Node.Retries).GetAwaiter().GetResult();
        ProofNodeFolders.RemoveFile(packed);
        run.Steps.Add(new ProofCompiledStepData { Step = ProofCompiledWords.STEP_PACK, Seconds = clock.Elapsed.TotalSeconds });
        return new ProofExportBlobData { BlobId = blobId, BlobSha256 = sha256, BlobBytes = bytes, Sha256 = result.Sha256, Bytes = result.Bytes };
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override string Verification => ProofResultWords.EXPORT_COMPILED;

    #endregion
}
