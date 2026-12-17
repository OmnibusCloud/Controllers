using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// The making of a replay profile once its toolchain is held: the toolchain's build held to the manifest's commit,
/// Mathlib's tool run (<see cref="ProofProfileMathlib"/>), every packed file it fetched hashed, the files unpacked by
/// the revision's <c>leantar</c> into the store as the revision's library (under the store's lock, as every part is
/// made), and the document written from what was made.
/// </summary>
internal sealed partial class ProofProfileMaker
{
    #region Constants

    /// <summary>The words <c>lean --version</c> names its build's commit with.</summary>
    private const string COMMIT = "commit ";

    #endregion

    #region Fields

    private readonly ProofNode m_node;
    private readonly ProofLeanSetup m_toolchain;
    private readonly ProofProfilePrograms m_programs;
    private readonly string m_folder;
    private readonly List<ProofPreparationStepData> m_steps;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the maker.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="toolchain">The revision's toolchain, held.</param>
    /// <param name="programs">The git and the curl Mathlib's tool runs; the portable git is held.</param>
    /// <param name="folder">The job's folder.</param>
    /// <param name="steps">Where each step's record goes.</param>
    public ProofProfileMaker(ProofNode node, ProofLeanSetup toolchain, ProofProfilePrograms programs, string folder, List<ProofPreparationStepData> steps)
    {
        m_node = node;
        m_toolchain = toolchain;
        m_programs = programs;
        m_folder = folder;
        m_steps = steps;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Holds a request to the rules before anything is fetched.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <exception cref="ProofPackageException">It is refused.</exception>
    public static void Ensure(ProofProfileRequestData request)
    {
        if (!string.Equals(request.RequiredControllerVersion, ControllerBuildInfo.VERSION, StringComparison.Ordinal))
            throw new ProofPackageException(ProofResultWords.VERSION_MISMATCH, $"this node runs Proof {ControllerBuildInfo.VERSION}; the request was made for another version");

        if (!ProofTickets.IsWellFormed(request.Ticket))
            throw new ProofPackageException(ProofResultWords.TICKET_INVALID, "the request has no ticket in the form of one");

        if (!VersionPattern().IsMatch(request.Lean ?? "") || !CommitPattern().IsMatch(request.LeanGithash ?? "") || !CommitPattern().IsMatch(request.Mathlib ?? "")
            || (request.MathlibTag is { } tag && !TagPattern().IsMatch(tag)))
            throw new ProofPackageException(ProofResultWords.PACKAGE_INVALID, "the request names no Lean version, Lean build, Mathlib commit or tag in the form of one");
    }

    /// <summary>
    /// Makes the profile.
    /// </summary>
    /// <param name="request">The revision.</param>
    /// <param name="replay">The revision's release, whose toolchain is held.</param>
    /// <param name="archives">The release's archives of every platform, as GitHub states them.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The document.</returns>
    /// <exception cref="ProofProfileException">A step failed.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public async Task<ProofProfileData> MakeAsync(ProofProfileRequestData request, ProofProfileReplay replay, List<ProofProfileArchiveData> archives, CancellationToken token)
    {
        if (Build(token) is not { } githash || !githash.Equals(request.LeanGithash, StringComparison.Ordinal))
            throw new ProofProfileException(ProofProfileFault.Contents, "the release is not the Lean build the manifest names");

        var places = ProofProfileMathlib.Run(m_toolchain, m_programs, m_folder, request.Lean, request.Mathlib, Record, token);
        var packed = Packed(places);
        if (packed.Count == 0)
            throw new ProofProfileException(ProofProfileFault.Fetch, "Mathlib's cache gave no compiled files for the revision");

        var ltar = new ProofProfileLtarData[packed.Count];
        ProofProfileParallel.For(packed.Count, index =>
        {
            var file = packed[index];
            ltar[index] = new ProofProfileLtarData { Key = Path.GetFileNameWithoutExtension(file), Sha256 = ProofPackageCodec.HashFile(file), Bytes = new FileInfo(file).Length };
        }, token);

        var made = await ProofProfileInstall.RunAsync(m_node, m_toolchain, replay, packed, ltar, m_steps, token).ConfigureAwait(false);
        return new ProofProfileData
        {
            Id = replay.Id,
            Lean = new ProofProfileLeanData { Version = request.Lean, Githash = request.LeanGithash, Archives = archives },
            Mathlib = new ProofProfileMathlibData { Commit = request.Mathlib, Tag = request.MathlibTag },
            Cache = new ProofProfileCacheData
            {
                Endpoint = ProofProfileReplay.ENDPOINT, Container = ProofProfileReplay.CONTAINER, Files = ltar.Length, Bytes = ltar.Sum(file => file.Bytes),
                Ltar = [.. ltar.OrderBy(file => file.Key, StringComparer.Ordinal)]
            },
            Environment = new ProofProfileEnvironmentData
            {
                Files = made.Entries.Count, Bytes = made.Bytes, ManifestSha256 = made.Sha256, ByKind = ProofProfileEnvironment.ByKind(made)
            },
            MachinesAgreed = 1,
            ReproducedFromSource = false
        };
    }

    #endregion

    #region Tools

    /// <summary>The commit the held toolchain's <c>lean --version</c> names; null when it names none.</summary>
    private string? Build(CancellationToken token)
    {
        var said = new ProofLeanPreludeLines();
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = m_toolchain.Lean, Arguments = ["--version"], Folder = m_folder, Environment = ProofLeanEnvironment.For(m_toolchain, m_folder, ""), WallCap = TimeSpan.FromMinutes(2)
        }, said, token);
        Record("lean --version", process);
        var text = said.Text;
        var at = text.IndexOf(COMMIT, StringComparison.Ordinal);
        return at < 0 || text.Length < at + COMMIT.Length + 40 ? null : text.Substring(at + COMMIT.Length, 40);
    }

    /// <summary>The packed files the tool fetched: those of the first folder that holds any.</summary>
    private static List<string> Packed(IReadOnlyList<string> places)
    {
        foreach (var place in places.Where(Directory.Exists))
        {
            var files = Directory.EnumerateFiles(place, "*" + ProofProfileLibrary.PACKED_SUFFIX).Where(file => KeyPattern().IsMatch(Path.GetFileNameWithoutExtension(file))).ToList();
            if (files.Count > 0)
                return files;
        }

        return [];
    }

    private void Record(string step, ProofProcessResult process)
    {
        lock (m_steps)
            m_steps.Add(new ProofPreparationStepData { Part = "mathlib", Stage = step, Seconds = process.Seconds, PeakBytes = process.PeakMemory });
    }

    [GeneratedRegex("^[0-9]+\\.[0-9]+\\.[0-9]+(-rc[0-9]+)?$")]
    private static partial Regex VersionPattern();

    [GeneratedRegex("^[0-9a-f]{40}$")]
    private static partial Regex CommitPattern();

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$")]
    private static partial Regex TagPattern();

    [GeneratedRegex("^[0-9a-f]{1,64}$")]
    private static partial Regex KeyPattern();

    #endregion
}
