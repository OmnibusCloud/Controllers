using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The host's bounded preflight of a <c>replay</c> (<c>proof.replayPreflight@1</c>): the manifest and the challenge
/// read within their bounds; the project blob's size and SHA-256 against the manifest (a pass over its bytes, never a
/// parse); for the export form the first line of the export, decompressed alone; the challenge's modules through the
/// challenge's rules; the options in their ranges and the rules of a replay's options; the profile the revision takes;
/// and each verification's cap, resolved from the sizes the manifest states or pending until its artifacts exist, a
/// resolved cap past the ceilings refusing the job. Nothing is sent to a node.
/// </summary>
internal static class ProofReplayPreflight
{
    #region Constants

    /// <summary>The sentence every replay preflight says.</summary>
    public const string READ_ONLY_THE_BOUNDED = "The full pre-check runs on the nodes, before any kernel; this preflight read the blob's size and digest, the first line and the manifest only.";

    /// <summary>The refusal of <c>allow_native</c> for a replay.</summary>
    public const string NATIVE_REFUSED = "'allow_native' cannot be true for a replay: the comparator needs every permitted axiom in the challenge's export, and a project's native-evaluation axioms never are.";

    /// <summary>The refusal of a fast stage for the export form.</summary>
    public const string STAGES_OF_EXPORT = "'stages' must be full for the export form: it has no fast stage.";

    /// <summary>The refusal of a challenge whose theorems are not the manifest's.</summary>
    public const string THEOREMS_DIFFER = "The challenge's theorems are not the manifest's main theorems.";

    /// <summary>The refusal of a blob that is not the manifest's.</summary>
    public const string BLOB_DIFFERS = "The project blob is not of the size and the SHA-256 the manifest states.";

    /// <summary>The refusal of a cap past the ceilings, by its verification.</summary>
    public const string CAP_OVER_CEILING = "The cap of '{0}', computed from the sizes the manifest states, passes the ceilings of 24 GiB of memory and 8 hours (cap_over_ceiling).";

    private const int BUFFER = 1 << 20;

    #endregion

    #region Functions

    /// <summary>
    /// Makes the preflight.
    /// </summary>
    /// <param name="manifest">The manifest's file.</param>
    /// <param name="challenge">The challenge's file.</param>
    /// <param name="project">The project blob's file.</param>
    /// <param name="options">The options as given.</param>
    /// <param name="cancellation">Ends the pass over the blob.</param>
    /// <returns>What the submission comes to, with what was read of it.</returns>
    /// <exception cref="IOException">A file of the host's could not be read.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static ProofReplayPreflightRun Of(string manifest, string challenge, string project, ProofReplayOptionsData options, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        var optionProblems = new List<string>(ProofReplayOptionsRules.Check(options));
        var resolved = ProofReplayOptionsRules.Resolve(ProofReplayOptionsRules.Readable(options));
        var manifestProblems = new List<string>();
        var read = ProofReplayManifestReader.Read(Bounded(manifest, ProofReplayManifestReader.MAX_BYTES), manifestProblems);

        if (resolved.AllowNative)
            optionProblems.Add(NATIVE_REFUSED);

        if (read?.Form == ProofRunWords.EXPORT && resolved.Stages != ProofStages.Full)
            optionProblems.Add(STAGES_OF_EXPORT);

        var (challengeRead, refusals) = Challenge(challenge);
        if (read is not null && challengeRead is not null && !challengeRead.Theorems.ToHashSet(StringComparer.Ordinal).SetEquals(read.Theorems))
            manifestProblems.Add(THEOREMS_DIFFER);

        var (bytes, sha256) = Digest(project, cancellation);
        var stated = read?.Export is { } export ? (export.BlobBytes, export.BlobSha256) : read?.Compiled is { } compiled ? (compiled.BlobBytes, compiled.BlobSha256) : (-1, "");
        var matches = read is not null && bytes == stated.Item1 && string.Equals(sha256, stated.Item2, StringComparison.Ordinal);
        if (read is not null && !matches)
            manifestProblems.Add(BLOB_DIFFERS);

        var meta = read?.Export is not null && matches ? Meta(project, read, cancellation) : null;
        if (meta is { IsAccepted: false })
            manifestProblems.Add($"The export's first line is refused ({meta.Verdict}): it is not lean4export of format 3.1.x for the manifest's Lean version and build.");

        var caps = read is null ? [] : ProofReplayCapsPlan.Preflight(read, resolved);
        manifestProblems.AddRange(caps.Where(cap => cap.State == ProofCapState.Resolved && !ProofReplayCapsPlan.InRange(cap)).Select(cap => string.Format(System.Globalization.CultureInfo.InvariantCulture,
            CAP_OVER_CEILING, ProofReplayCapsPlan.Word(cap.Verification))));

        var pinned = read is not null && ProofReplayCapsPlan.IsPinned(read);
        var data = new ProofReplayPreflightData
        {
            Runnable = read is not null && challengeRead is not null && manifestProblems.Count == 0 && optionProblems.Count == 0 && refusals.Count == 0 && matches && meta is not { IsAccepted: false },
            Form = read?.Form switch { ProofRunWords.EXPORT => ProofForm.Export, ProofRunWords.COMPILED => ProofForm.Compiled, _ => null },
            Stages = resolved.Stages,
            ManifestProblems = manifestProblems,
            BlobBytes = bytes,
            BlobSha256Matches = matches,
            MetaLine = meta is null ? "" : $"{meta.Exporter} {meta.ExporterVersion}, format {meta.Format}, Lean {meta.Lean} ({meta.LeanGithash})",
            ChallengeRefusals = refusals,
            OptionProblems = optionProblems,
            Theorems = [.. read?.Theorems ?? []],
            PermittedAxioms = [.. resolved.PermittedAxioms],
            AllowNative = resolved.AllowNative,
            ProfileId = read is null ? "" : pinned ? ProofProfilePins.ID : ProofProfileReplay.IdOf(read.Lean, read.Mathlib),
            ProfileState = read is null ? null : pinned ? ProofProfileState.Pinned : ProofProfileState.ToMake,
            Caps = caps,
            Messages = [READ_ONLY_THE_BOUNDED]
        };

        return new ProofReplayPreflightRun
        {
            Data = data,
            Manifest = read,
            Challenge = challengeRead,
            Options = resolved,
            Meta = meta,
            ProjectBytes = bytes,
            ProjectSha256 = sha256
        };
    }

    /// <summary>The words a refused preflight ends a run with: every sentence and every refusal of the challenge, the first of each.</summary>
    /// <param name="data">The preflight.</param>
    /// <returns>The words.</returns>
    public static string Refusal(ProofReplayPreflightData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        var said = data.ManifestProblems.Concat(data.OptionProblems)
            .Concat(data.ChallengeRefusals.Select(refusal => $"the challenge's module {refusal.Row} is refused ({refusal.Code}): {refusal.Reason}"))
            .ToList();
        if (!data.BlobSha256Matches && !said.Contains(BLOB_DIFFERS))
            said.Add(BLOB_DIFFERS);

        return "The replay is not run: " + string.Join(" ", said.Take(8)) + (said.Count > 8 ? $" And {said.Count - 8} more." : "");
    }

    #endregion

    #region Tools

    /// <summary>A file's bytes when it is within a bound; none when it is larger, which the reader refuses as no document.</summary>
    private static ReadOnlyMemory<byte> Bounded(string path, int bound)
    {
        return new FileInfo(path).Length > bound ? ReadOnlyMemory<byte>.Empty : File.ReadAllBytes(path);
    }

    /// <summary>The challenge read, then held to the challenge's rules; a document's problems are refusals of the challenge too.</summary>
    private static (ProofChallengeData? Read, List<ProofRefusalData> Refusals) Challenge(string path)
    {
        var problems = new List<string>();
        var challenge = ProofReplayChallengeReader.Read(Bounded(path, ProofReplayChallengeReader.MAX_BYTES), problems);
        var refusals = problems.Select(problem => new ProofRefusalData
        {
            Field = ProofDocumentWords.FIELD_CHALLENGE,
            Code = problem == ProofReplayChallengeReader.NOT_JSON ? ProofRunRefusals.ROW_MALFORMED : ProofRunRefusals.FIELD_INVALID,
            Reason = problem
        }).ToList();

        if (challenge is not null)
            refusals.AddRange(ProofChallengeModules.Check(challenge.Modules, challenge.Theorems));

        return (challenge, refusals);
    }

    /// <summary>The blob's size and SHA-256: one pass over its bytes, never a parse.</summary>
    private static (long Bytes, string Sha256) Digest(string path, CancellationToken cancellation)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BUFFER, FileOptions.SequentialScan);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BUFFER];
        long bytes = 0;
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            cancellation.ThrowIfCancellationRequested();
            hash.AppendData(buffer, 0, read);
            bytes += read;
        }

        return (bytes, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    /// <summary>The export's first line, decompressed alone when the blob is zstd.</summary>
    private static ProofExportMetaData Meta(string path, ProofReplayManifestData manifest, CancellationToken cancellation)
    {
        var expectations = new ProofExportExpectations { Lean = manifest.Lean, LeanGithash = manifest.LeanGithash, Bytes = manifest.Export!.Bytes, BlobBytes = manifest.Export.BlobBytes };
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BUFFER);
        return manifest.Export.Compression == ProofRunWords.ZSTD
            ? ProofExportZstd.ReadMeta(stream, expectations, cancellation: cancellation)
            : ProofExportPrecheck.ReadMeta(stream, expectations, cancellation: cancellation);
    }

    #endregion
}
