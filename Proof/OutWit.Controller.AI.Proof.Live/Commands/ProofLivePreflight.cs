using System.Globalization;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Live.Commands;

/// <summary>
/// <c>preflight</c>: uploads an item set, runs <c>ProofPreflight</c> with the options, and prints
/// what it says: whether a run would start, the rows taken and refused (by code, the first
/// refusals in full), the challenges, the options as the controller checks and resolves them, the
/// nominal bound and the packages a run would make. Nothing is sent to a machine. With a folder
/// the preflight is saved there for <c>expect</c>.
/// </summary>
internal sealed class ProofLivePreflight
{
    #region Constants

    /// <summary>The script.</summary>
    public const string SCRIPT = "ProofPreflight";

    private const string RESULT = "result";
    private const int SHOWN_REFUSALS = 20;

    #endregion

    #region Fields

    private readonly ProofLiveSession m_session;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the command.
    /// </summary>
    /// <param name="session">The server, the output and the rule.</param>
    public ProofLivePreflight(ProofLiveSession session)
    {
        m_session = session;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Runs the preflight of an item set.
    /// </summary>
    /// <param name="path">The item set.</param>
    /// <param name="options">The run's options as given.</param>
    /// <param name="folder">Where the preflight is saved; null keeps it nowhere.</param>
    /// <param name="ct">Stops the local waiting.</param>
    /// <returns>The exit code: 0 when a run would start and the options are taken, 1 otherwise.</returns>
    public async Task<int> RunAsync(string path, ProofCheckOptionsData options, string? folder, CancellationToken ct)
    {
        Output.WriteLine($"options  : {ProofLiveOptions.Describe(options)}");
        var blob = await ProofLiveInput.UploadAsync(m_session, "items", path, ct);

        var (job, exit) = await ProofLiveWait.SubmitAsync(m_session, SCRIPT, [blob, options], "where it reads the set and sends nothing to a machine", ct);
        if (job == null)
            return exit;

        var preflight = await job.ResultAsync<ProofCheckPreflightData>(RESULT, ct);
        if (preflight == null)
        {
            Output.WriteLine($"{ProofLiveGuard.LOUD}no preflight came back");
            return ProofLiveExitCodes.FAILED;
        }

        Print(preflight);
        if (folder != null)
            Output.WriteLine($"saved    : {ProofLivePreflightFile.Write(folder, ProofLivePreflightFile.CHECK, preflight)}");

        return preflight.Runnable && preflight.OptionProblems.Count == 0 ? ProofLiveExitCodes.OK : ProofLiveExitCodes.FAILED;
    }

    /// <summary>
    /// Prints a preflight.
    /// </summary>
    /// <param name="p">The preflight.</param>
    public void Print(ProofCheckPreflightData p)
    {
        Line("runnable", p.Runnable ? "yes" : "NO: a run would not start", !p.Runnable);
        Line("rows", $"{p.Rows}: {p.Accepted} taken, {p.Refused} refused; {p.BytesRead} bytes read, sha256 {p.BytesReadSha256}");
        if (p.Refused > 0)
        {
            Line("refused", Counts(p.RefusalCodes));
            foreach (var refusal in p.Refusals.Take(SHOWN_REFUSALS))
                Line("", ProofLiveOptions.Describe(refusal));

            if (p.Refused > Math.Min(p.Refusals.Count, SHOWN_REFUSALS))
                Line("", $"and {p.Refused - Math.Min(p.Refusals.Count, SHOWN_REFUSALS)} more");
        }

        Line("challenges", $"{p.Challenges} key(s), each elaborated and exported once");
        Line("options", $"profile {p.Profile}, max_heartbeats {p.MaxHeartbeats}, hard_cap_s {p.HardCapSeconds}, axioms {string.Join(" ", p.PermittedAxioms)}, " +
                        $"allow_native {(p.AllowNative ? "true" : "false")}, confirm {ProofLiveOptions.WordOf(p.Confirm)} ({Number(p.ConfirmRate)}), recheck_rate {Number(p.RecheckRate)}");
        if (p.OptionProblems.Count == 0)
        {
            Line("checked", "the options are taken");
        }
        else
        {
            Line("checked", "THE OPTIONS ARE REFUSED (the set was read with each such option at its default)", true);
            foreach (var problem in p.OptionProblems)
                Line("", problem, true);
        }

        Line("bound", $"{p.NominalCheckBoundSeconds} s: the items' own caps, a bound and not an estimate");
        Line("packages", $"{p.Packages}, at most {p.ItemsPerPackage} item(s) each");
        foreach (var message in p.Messages)
            Line("", message);
    }

    #endregion

    #region Tools

    private static string Counts(IReadOnlyList<ProofCountData> counts)
    {
        return counts.Count == 0 ? "-" : string.Join(", ", counts.Select(count => $"{(count.Name.Length == 0 ? "(none)" : count.Name)} {count.Count}"));
    }

    private static string Number(double value)
    {
        return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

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
