using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Live.Commands;

/// <summary>
/// <c>replay-preflight</c>: uploads a manifest, a challenge and a project, runs
/// <c>ProofReplayPreflight</c> with the options, and prints what they come to: whether a replay
/// would start, the form and the stages, the manifest's problems, the project's blob against the
/// manifest, the export's first line, the challenge's refusals, the theorems, the policy, the
/// profile and the caps of each verification. Nothing is sent to a machine. With a folder the
/// preflight is saved there for <c>expect</c>.
/// </summary>
internal sealed class ProofLiveReplayPreflight
{
    #region Constants

    /// <summary>The script.</summary>
    public const string SCRIPT = "ProofReplayPreflight";

    private const string RESULT = "result";
    private const double BYTES_PER_GIB = 1024.0 * 1024.0 * 1024.0;

    #endregion

    #region Fields

    private readonly ProofLiveSession m_session;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the command.
    /// </summary>
    /// <param name="session">The server, the output and the rule.</param>
    public ProofLiveReplayPreflight(ProofLiveSession session)
    {
        m_session = session;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Runs the preflight of a submission.
    /// </summary>
    /// <param name="manifest">The manifest (<c>proof-replay-manifest/1</c>).</param>
    /// <param name="challenge">The challenge (<c>proof-challenge/1</c>).</param>
    /// <param name="project">The project: an export or the compiled files.</param>
    /// <param name="options">The replay's options as given.</param>
    /// <param name="folder">Where the preflight is saved; null keeps it nowhere.</param>
    /// <param name="ct">Stops the local waiting.</param>
    /// <returns>The exit code: 0 when a replay would start, 1 otherwise.</returns>
    public async Task<int> RunAsync(string manifest, string challenge, string project, ProofReplayOptionsData options, string? folder, CancellationToken ct)
    {
        Output.WriteLine($"options  : {ProofLiveOptions.Describe(options)}");
        var blobs = await ProofLiveReplayInputs.UploadAsync(m_session, manifest, challenge, project, ct);

        var (job, exit) = await ProofLiveWait.SubmitAsync(m_session, SCRIPT, [blobs.Manifest, blobs.Challenge, blobs.Project, options],
            "where it reads the submission and sends nothing to a machine", ct);
        if (job == null)
            return exit;

        var preflight = await job.ResultAsync<ProofReplayPreflightData>(RESULT, ct);
        if (preflight == null)
        {
            Output.WriteLine($"{ProofLiveGuard.LOUD}no preflight came back");
            return ProofLiveExitCodes.FAILED;
        }

        Print(preflight);
        if (folder != null)
            Output.WriteLine($"saved    : {ProofLivePreflightFile.Write(folder, ProofLivePreflightFile.REPLAY, preflight)}");

        return preflight.Runnable ? ProofLiveExitCodes.OK : ProofLiveExitCodes.FAILED;
    }

    /// <summary>
    /// Prints a preflight.
    /// </summary>
    /// <param name="p">The preflight.</param>
    public void Print(ProofReplayPreflightData p)
    {
        Line("runnable", p.Runnable ? "yes" : "NO: a replay would not start", !p.Runnable);
        Line("form", $"{(p.Form is { } form ? ProofLiveOptions.WordOf(form) : "(the manifest does not say)")}, stages {ProofLiveOptions.WordOf(p.Stages)}");
        foreach (var problem in p.ManifestProblems)
            Line("manifest", problem, true);

        Line("project", $"{p.BlobBytes} bytes; size and sha256 the manifest's: {(p.BlobSha256Matches ? "yes" : "NO")}", !p.BlobSha256Matches);
        Line("export", p.MetaLine.Length == 0 ? "(no first line was read)" : p.MetaLine);
        foreach (var refusal in p.ChallengeRefusals)
            Line("challenge", ProofLiveOptions.Describe(refusal), true);

        if (p.ChallengeRefusals.Count == 0)
            Line("challenge", "its modules are taken");

        foreach (var problem in p.OptionProblems)
            Line("options", problem, true);

        Line("theorems", string.Join(", ", p.Theorems));
        Line("policy", $"axioms {string.Join(" ", p.PermittedAxioms)}, allow_native {(p.AllowNative ? "true" : "false")}");
        Line("profile", $"{p.ProfileId} ({(p.ProfileState is { } state ? ProofLiveOptions.WordOf(state) : "?")})");
        foreach (var cap in p.Caps)
        {
            var figures = cap.MemoryBytes is { } memory && cap.WallSeconds is { } wall
                ? $": {memory / BYTES_PER_GIB:F2} GiB, {wall} s{(cap.Machines is { } machines ? $", {machines} machine(s)" : "")}"
                : "";
            Line("cap", $"{ProofLiveOptions.WordOf(cap.Verification)} {ProofLiveOptions.WordOf(cap.State)}{figures}");
        }

        foreach (var message in p.Messages)
            Line("", message);
    }

    #endregion

    #region Tools

    private void Line(string label, string text, bool loud = false)
    {
        var prefix = loud ? ProofLiveGuard.LOUD : "  ";
        Output.WriteLine(label.Length == 0 ? $"{prefix}{"",-10}  {text}" : $"{prefix}{label,-10}: {text}");
    }

    #endregion

    #region Properties

    private TextWriter Output => m_session.Output;

    #endregion
}
