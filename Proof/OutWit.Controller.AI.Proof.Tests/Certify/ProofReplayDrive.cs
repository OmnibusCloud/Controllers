using System.Text;
using System.Text.Json;
using MemoryPack;
using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// A whole <c>replay</c> without an engine: the server's activities called one after another as <c>ProofReplay</c> calls
/// them, and between them machines whose answers the test writes by hand (<see cref="Answer"/>). Without a word from the
/// test a machine is honest: every step makes what it is asked, every verification accepts. A copy the test answers with
/// null brought nothing back. The platform binds every answer to its package unless the test says it does not, of them
/// all (an older Grid) or of one (<see cref="Said"/>). The same machines answer the copies of a whole <c>ProofReplay</c> through the engine (<see cref="ProofReplayHost"/>),
/// which gives the drive the engine's blobs.
/// </summary>
internal sealed class ProofReplayDrive : IDisposable
{
    #region Constants

    /// <summary>The main theorem of the drive's project.</summary>
    public const string THEOREM = "sum_true";

    /// <summary>A Mathlib commit that is not the check profile's.</summary>
    public const string OTHER_MATHLIB = "d88814353fcbcc0461c55b2a4585d3f44d903df1";

    /// <summary>The Lean of that revision.</summary>
    public const string OTHER_LEAN = "4.36.0-rc1";

    /// <summary>Its build.</summary>
    public const string OTHER_GITHASH = "c9afcddf514a6772bd4d649f7cfc04eff0b9f15e";

    #endregion

    #region Constructors

    /// <summary>Makes a drive in a folder of its own.</summary>
    /// <param name="blobs">The server's blobs; null: a store in the drive's folder.</param>
    public ProofReplayDrive(ProofTestBlobService? blobs = null)
    {
        Root = Path.Combine(Path.GetTempPath(), "proof-replay-drive-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(Root, "work"));
        Blobs = blobs ?? new ProofTestBlobService(Path.Combine(Root, "blobs"));
        Call = new ProofHostCall(Blobs, Path.Combine(Root, "work"));
    }

    #endregion

    #region Functions

    /// <summary>Stores a submission: its manifest, its challenge and its project blob.</summary>
    /// <param name="form"><c>export</c> or <c>compiled</c>.</param>
    /// <param name="pinned">Whether the revision is the check profile's.</param>
    /// <param name="modules">The compiled form's modules.</param>
    /// <param name="change">Told of the manifest and the challenge as JSON objects before they are stored.</param>
    /// <returns>The three blobs.</returns>
    public async Task<(Guid Manifest, Guid Challenge, Guid Project)> SubmitAsync(string form = ProofRunWords.EXPORT, bool pinned = true, int modules = 6,
        Action<Dictionary<string, object?>, Dictionary<string, object?>>? change = null)
    {
        var (manifest, challenge, project) = Submission(form, pinned, modules, change);
        return (await Blobs.UploadBytesAsync(manifest, "manifest.json"), await Blobs.UploadBytesAsync(challenge, "challenge.json"), await Blobs.UploadBytesAsync(project, "project.bin"));
    }

    /// <summary>A submission's three files: its manifest, its challenge and its project.</summary>
    /// <param name="form"><c>export</c> or <c>compiled</c>.</param>
    /// <param name="pinned">Whether the revision is the check profile's.</param>
    /// <param name="modules">The compiled form's modules.</param>
    /// <param name="change">Told of the manifest and the challenge as JSON objects before they are written.</param>
    /// <returns>Their bytes.</returns>
    public static (byte[] Manifest, byte[] Challenge, byte[] Project) Submission(string form = ProofRunWords.EXPORT, bool pinned = true, int modules = 6,
        Action<Dictionary<string, object?>, Dictionary<string, object?>>? change = null)
    {
        var project = form == ProofRunWords.EXPORT ? ProofExportSample.Base().Export.ToBytes() : Encoding.UTF8.GetBytes("the archive of compiled files, read by the nodes only");
        var digest = ProofProfileSample.Digest(project);
        var manifest = new Dictionary<string, object?>
        {
            ["schema"] = "proof-replay-manifest/1",
            ["form"] = form,
            ["lean"] = pinned ? ProofProfilePins.LEAN_VERSION : OTHER_LEAN,
            ["lean_githash"] = pinned ? ProofProfilePins.LEAN_GITHASH : OTHER_GITHASH,
            ["mathlib"] = pinned ? ProofProfilePins.MATHLIB_COMMIT : OTHER_MATHLIB,
            ["project"] = new Dictionary<string, object?> { ["name"] = "Sample", ["url"] = "https://example.org/sample", ["commit"] = "0123456789abcdef0123456789abcdef01234567" },
            ["theorems"] = new[] { THEOREM },
            ["export"] = form == ProofRunWords.EXPORT
                ? new Dictionary<string, object?> { ["blob_sha256"] = digest, ["blob_bytes"] = project.Length, ["compression"] = "none", ["sha256"] = digest, ["bytes"] = project.Length, ["command"] = "lake env leanexport Sample -- sum_true" }
                : null,
            ["compiled"] = form == ProofRunWords.COMPILED
                ? new Dictionary<string, object?>
                {
                    ["blob_sha256"] = digest, ["blob_bytes"] = project.Length, ["archive"] = "zip", ["solution_module"] = "Sample.M0",
                    ["modules"] = Enumerable.Range(0, modules).Select(place => new Dictionary<string, object?>
                    {
                        ["module"] = $"Sample.M{place}", ["olean"] = ProofProfileSample.Digest([(byte)place]), ["olean_server"] = null, ["olean_private"] = null, ["ir"] = null
                    }).ToList()
                }
                : null,
            ["sources"] = null
        };

        var challenge = new Dictionary<string, object?>
        {
            ["schema"] = "proof-challenge/1",
            ["source"] = "job_owner",
            ["catalogue"] = null,
            ["modules"] = new[] { new Dictionary<string, object?> { ["name"] = "Sample.Challenge", ["text"] = "import Mathlib\n\ntheorem sum_true : True := sorry\n" } },
            ["theorems"] = new[] { THEOREM },
            ["options"] = new Dictionary<string, object?> { ["autoImplicit"] = false }
        };

        change?.Invoke(manifest, challenge);
        return (JsonSerializer.SerializeToUtf8Bytes(manifest), JsonSerializer.SerializeToUtf8Bytes(challenge), project);
    }

    /// <summary>Runs a replay the way its script does, to its certificate.</summary>
    /// <param name="submission">The three blobs.</param>
    /// <param name="options">The options; null: the defaults.</param>
    /// <param name="machines">How many machines the host says can take a batch; null: it cannot say.</param>
    /// <returns>The ledger after the certificate.</returns>
    public async Task<Guid> RunAsync((Guid Manifest, Guid Challenge, Guid Project) submission, ProofReplayOptionsData? options = null, int? machines = 3)
    {
        Run = await ProofReplayBegin.RunAsync(submission.Manifest, submission.Challenge, submission.Project, options ?? new ProofReplayOptionsData(), Call);
        foreach (var word in ProofReplayStep.ROUNDS)
        {
            var (step, again) = ProofReplayStep.Of(word)!.Value;
            var ledger = await ProofReplayLedger.OpenAsync(Run, Blobs);
            var (packages, _) = ProofReplayPlan.Run(ledger, step, again, machines);
            Sent[word] = packages = word == Unsent ? [] : packages;
            var copies = again ? ProofReplayStep.AGAIN_COPIES : ProofReplayStep.FIRST_COPIES;
            var returned = new List<object?>();
            foreach (var (package, place) in packages.Select((package, place) => (package, place)))
            {
                for (var copy = 0; copy < copies + More(word, package); copy++)
                {
                    var said = Answer?.Invoke(word, package, copy);
                    var result = said is null ? await HonestAsync(package, copy) : said.Result;
                    if (result is not null && Bound && said is not { Bound: false })
                        ProofReplayBindings.Bind(package, result);

                    returned.Add(result);
                }
            }

            Returned[word] = returned;
            ledger = await ProofReplayLedger.OpenAsync(Run, Blobs);
            await ProofReplayTake.RunAsync(ledger, step, again, packages, returned, Call);
            Run = await ledger.StoreAsync(Call.Folder);
        }

        Taken = Run;
        Run = (await ProofReplayCertify.RunAsync(Run, Call)).BlobId;
        return Run;
    }

    /// <summary>A document of the certified run.</summary>
    /// <param name="word">The document's word.</param>
    /// <returns>The document.</returns>
    public async Task<JsonElement> DocumentAsync(string word)
    {
        var document = (await ProofReplayLedger.OpenAsync(Run, Blobs)).Document(word);
        using var parsed = JsonDocument.Parse(await File.ReadAllBytesAsync(await Blobs.GetLocalPathAsync(document.BlobId)));
        return parsed.RootElement.Clone();
    }

    /// <summary>What an honest machine answers to a package.</summary>
    /// <param name="package">The package.</param>
    /// <param name="copy">Which copy.</param>
    /// <returns>The answer.</returns>
    public async Task<object> HonestAsync(object package, int copy)
    {
        switch (package)
        {
            case ProofProfileRequestData request:
                var profile = Profile(request);
                var bytes = MemoryPackSerializer.Serialize(profile);
                return new ProofProfileMadeData
                {
                    Ticket = request.Ticket,
                    Profile = new ProofProfileRefData
                    {
                        Id = profile.Id, ManifestSha256 = profile.Environment.ManifestSha256, BlobId = await Blobs.UploadBytesAsync(bytes, "profile.bin"),
                        Sha256 = ProofProfileSample.Digest(bytes), Bytes = bytes.Length
                    },
                    LtarFiles = 3, LtarBytes = 300, EnvironmentFiles = profile.Environment.Files, EnvironmentBytes = profile.Environment.Bytes, Seconds = 1
                };
            case ProofChallengePackageData challenge:
                return new ProofChallengeExportData
                {
                    Ticket = challenge.Ticket, Execution = ProofResultWords.COMPLETED, Export = await ExportAsync("challenge"), Precheck = Precheck("challenge"), Seconds = 2, PeakBytes = 1 << 20,
                    Sandbox = ProofResultWords.NONE
                };
            case ProofCompiledPackageData { Verification: ProofResultWords.EXPORT_COMPILED } compiled:
                return new ProofCompiledExportData
                {
                    Ticket = compiled.Ticket, Execution = ProofResultWords.COMPLETED, Export = await ExportAsync("solution"), Precheck = Precheck("solution"),
                    ChallengeSha256 = compiled.Challenge!.Sha256, CheckOutcome = ProofRunWords.PASSED, CheckExecution = ProofResultWords.COMPLETED, AxiomsUsed = [.. ProofAxioms.STANDARD],
                    Steps = [new ProofCompiledStepData { Step = "export", Seconds = 3, PeakBytes = 1 << 20 }, new ProofCompiledStepData { Step = "check", Seconds = 2, PeakBytes = 1 << 19 }],
                    Seconds = 5, PeakBytes = 1 << 20, Sandbox = ProofResultWords.BWRAP
                };
            case ProofCompiledPackageData batch:
                var rows = batch.Batch.Select(index => new ProofModuleRowData { Index = index, Module = $"Sample.M{index}", Execution = ProofResultWords.COMPLETED, Outcome = ProofResultWords.ACCEPTED, ExitCode = 0, Seconds = 1, PeakBytes = 1 << 18 }).ToList();
                return await Replayed(batch, rows);
            default:
                var full = (ProofVerificationPackageData)package;
                return Verified(full, ProofResultWords.ACCEPTED);
        }
    }

    /// <summary>A copy of the full stage that came to an outcome, inputs as its package names them.</summary>
    /// <param name="package">The package.</param>
    /// <param name="outcome">The outcome.</param>
    /// <param name="refusal">A refusal of the export, or empty.</param>
    /// <returns>The copy.</returns>
    public static ProofVerificationResultData Verified(ProofVerificationPackageData package, string outcome, string refusal = "")
    {
        return new ProofVerificationResultData
        {
            Verification = package.Verification,
            Ticket = package.Ticket,
            Precheck = Precheck("solution", refusal.Length > 0 && refusal != ProofRunRefusals.EXPORT_DIGEST_MISMATCH ? refusal : ProofExportCodes.ACCEPTED),
            ExportSha256 = package.ExportSha256,
            ChallengeExportSha256 = package.ChallengeExportSha256,
            Refusal = refusal,
            Ending = refusal.Length > 0 ? null : new ProofEndingData { ExitCode = outcome == ProofResultWords.ACCEPTED ? 0 : 1, Message = outcome == ProofResultWords.ACCEPTED ? "Your solution is okay!" : "the kernel said no" },
            Execution = ProofResultWords.COMPLETED,
            Outcome = refusal.Length > 0 ? ProofResultWords.UNDETERMINED : outcome,
            Seconds = package.Verification == ProofResultWords.COMPARE ? 80 : 20,
            PeakBytes = 1L << 30,
            Caps = package.Caps.Clone(),
            Sandbox = ProofResultWords.BWRAP
        };
    }

    /// <summary>A copy of the full stage whose program did not end by itself.</summary>
    /// <param name="package">The package.</param>
    /// <param name="execution">How it ended.</param>
    /// <param name="message">What it said.</param>
    /// <returns>The copy.</returns>
    public static ProofVerificationResultData Failed(ProofVerificationPackageData package, string execution, string message = "")
    {
        var failed = Verified(package, ProofResultWords.UNDETERMINED);
        failed.Execution = execution;
        failed.Ending = new ProofEndingData { Signal = 11, Message = message };
        return failed;
    }

    /// <summary>The fast stage's copy of a batch from its rows.</summary>
    /// <param name="batch">The package.</param>
    /// <param name="rows">The rows.</param>
    /// <returns>The copy.</returns>
    public async Task<ProofReplayModulesData> Replayed(ProofCompiledPackageData batch, List<ProofModuleRowData> rows)
    {
        var path = Path.Combine(Root, $"{Guid.NewGuid():N}-rows.bin");
        ProofPackageWriter.Write(path, ProofPackageKind.ModuleRows, rows);
        var rejected = rows.Count(row => row.Outcome == ProofResultWords.KERNEL_REJECTED);
        return new ProofReplayModulesData
        {
            Ticket = batch.Ticket, Execution = ProofResultWords.COMPLETED, Outcome = rejected > 0 ? ProofResultWords.KERNEL_REJECTED : ProofResultWords.ACCEPTED,
            Modules = rows.Count, Accepted = rows.Count - rejected, Rejected = rejected, RowsBlobId = await Blobs.UploadFileAsync(path), RowsSha256 = ProofPackageCodec.HashFile(path),
            RowsBytes = new FileInfo(path).Length, Seconds = rows.Count, PeakBytes = 1 << 18, Sandbox = ProofResultWords.BWRAP
        };
    }

    #endregion

    #region Tools

    /// <summary>An export the steps make, the same bytes on every machine.</summary>
    private async Task<ProofExportBlobData> ExportAsync(string what)
    {
        var bytes = Encoding.UTF8.GetBytes($"an export of the {what}\n");
        return new ProofExportBlobData { BlobId = await Blobs.UploadBytesAsync(bytes, what + ".zst"), BlobSha256 = ProofProfileSample.Digest(bytes), BlobBytes = bytes.Length, Sha256 = ProofProfileSample.Digest(Encoding.UTF8.GetBytes(what)), Bytes = 1_000 };
    }

    /// <summary>A pre-check's verdict and counts, the standard axioms used.</summary>
    private static ProofExportCheckData Precheck(string what, string verdict = ProofExportCodes.ACCEPTED)
    {
        // A refusal stops the reader where it found it: no counts, the repeated-entry rule not finished, no axioms.
        if (verdict != ProofExportCodes.ACCEPTED)
            return new ProofExportCheckData { Verdict = verdict, Line = 50, Reason = "the export breaks a rule", Sha256 = ProofProfileSample.Digest(Encoding.UTF8.GetBytes(what)), Bytes = 1_000 };

        return new ProofExportCheckData
        {
            Verdict = verdict, Sha256 = ProofProfileSample.Digest(Encoding.UTF8.GetBytes(what)), Bytes = 1_000, Lines = 50, Names = 10, Levels = 2, Expressions = 30, Constants = 8, Theorems = 1,
            LongestLine = 80, LargestLiteralDigits = 1, DeepestTerm = 6, DuplicatesChecked = true, AxiomsUsed = verdict == ProofExportCodes.ACCEPTED ? [.. ProofAxioms.Canonical(ProofAxioms.STANDARD)] : null
        };
    }

    private static ProofProfileData Profile(ProofProfileRequestData request)
    {
        return new ProofProfileData
        {
            Id = ProofProfileReplay.IdOf(request.Lean, request.Mathlib),
            Lean = new ProofProfileLeanData { Version = request.Lean, Githash = request.LeanGithash },
            Mathlib = new ProofProfileMathlibData { Commit = request.Mathlib },
            Environment = new ProofProfileEnvironmentData { Files = 30, Bytes = 3_000, ManifestSha256 = ProofProfileSample.Digest(Encoding.UTF8.GetBytes("the revision's manifest")) }
        };
    }

    #endregion

    #region IDisposable

    /// <summary>Removes the drive's folder.</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    #endregion

    #region Properties

    /// <summary>The drive's folder.</summary>
    public string Root { get; }

    /// <summary>The server's blobs.</summary>
    public ProofTestBlobService Blobs { get; }

    /// <summary>What the server's activities work with.</summary>
    public ProofHostCall Call { get; }

    /// <summary>The run's ledger.</summary>
    public Guid Run { get; private set; }

    /// <summary>The run's ledger with every round in it, as it was before the certificate: that one names the documents and holds no answer any more.</summary>
    public Guid Taken { get; private set; }

    /// <summary>What each round sent, by its word.</summary>
    public Dictionary<string, List<object>> Sent { get; } = [];

    /// <summary>What each round returned, by its word.</summary>
    public Dictionary<string, List<object?>> Returned { get; } = [];

    /// <summary>The test's answer to a copy: a round's word, the package and the copy's place give a result (null: nothing came back); null: the honest machine's.</summary>
    public Func<string, object, int, Said?>? Answer { get; set; }

    /// <summary>The round whose packages never reach the script: its variable kept the empty collection it had; null: none.</summary>
    public string? Unsent { get; set; }

    /// <summary>Whether the platform binds every answer to its package (Grid 1.4.0 and later).</summary>
    public bool Bound { get; set; } = true;

    /// <summary>How many answers more than were asked for come for a package of a round.</summary>
    public Func<string, object, int> More { get; set; } = (_, _) => 0;

    #endregion

    #region Types

    /// <summary>What a test says a copy answers.</summary>
    /// <param name="Result">The result; null: nothing came back.</param>
    /// <param name="Bound">Whether the platform binds it to its package, where it binds any.</param>
    internal sealed record Said(object? Result, bool Bound = true);

    #endregion
}
