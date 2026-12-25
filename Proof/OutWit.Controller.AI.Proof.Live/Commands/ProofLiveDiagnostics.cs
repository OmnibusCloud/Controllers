using System.Text.Json;
using OutWit.Controller.AI.Proof.Live.Documents;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Model;
using static OutWit.Controller.AI.Proof.Live.Documents.ProofLiveJson;

namespace OutWit.Controller.AI.Proof.Live.Commands;

/// <summary>
/// <c>diagnostics</c>: runs <c>ProofRuntimeDiagnostics</c> and prints what the controller of the
/// server's process carries and can do, then the capabilities document, held to its schema and to
/// the rule that it names no machine (and saved when a folder is named).
/// </summary>
internal sealed class ProofLiveDiagnostics
{
    #region Constants

    /// <summary>The script.</summary>
    public const string SCRIPT = "ProofRuntimeDiagnostics";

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
    public ProofLiveDiagnostics(ProofLiveSession session)
    {
        m_session = session;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Runs the diagnostics.
    /// </summary>
    /// <param name="folder">Where the capabilities document is saved; null keeps it nowhere.</param>
    /// <param name="ct">Stops the local waiting.</param>
    /// <returns>The exit code: 0 when the job completed and the capabilities hold; 3 when they name a machine.</returns>
    public async Task<int> RunAsync(string? folder, CancellationToken ct)
    {
        var schema = ProofLiveDocuments.SchemaOf(ProofLiveDocuments.CAPABILITIES);
        var (job, exit) = await ProofLiveWait.SubmitAsync(m_session, SCRIPT, [], "where it runs on the server alone", ct);
        if (job == null)
            return exit;

        var diagnostics = await job.ResultAsync<ProofRuntimeDiagnosticsData>(RESULT, ct);
        if (diagnostics == null)
        {
            Output.WriteLine($"{ProofLiveGuard.LOUD}no diagnostics came back");
            return ProofLiveExitCodes.FAILED;
        }

        Print(diagnostics);

        var blob = await job.ResultAsync<Guid?>(ProofLiveDocuments.CAPABILITIES.Variable, ct);
        if (blob == null)
        {
            Output.WriteLine($"{ProofLiveGuard.LOUD}capabilities: none came back");
            return ProofLiveExitCodes.FAILED;
        }

        m_session.Leaks.Allow(blob.Value);
        var keep = folder != null;
        var path = Path.Combine(Path.GetTempPath(), $"proof-live-capabilities-{Guid.NewGuid():N}.json");
        if (folder != null)
        {
            Directory.CreateDirectory(folder);
            path = Path.Combine(folder, ProofLiveDocuments.CAPABILITIES.File);
        }

        try
        {
            await m_session.Server.DownloadAsync(blob.Value, path, null, ct);
            var verdict = ProofLiveDocumentCheck.CheckFile(path, schema, false);
            Output.WriteLine($"capabilities: {verdict.Bytes} bytes{(keep ? $", saved as {ProofLiveDocuments.CAPABILITIES.File}" : "")}: " +
                             $"{(verdict.IsValid ? $"valid ({schema.Name})" : $"DOES NOT HOLD TO {schema.Name}")}");
            foreach (var error in verdict.Errors)
                Output.WriteLine($"{ProofLiveGuard.LOUD}  {error}");

            var leaks = m_session.Leaks.FindInFile(path, false);
            foreach (var leak in leaks)
                Output.WriteLine($"{ProofLiveGuard.LOUD}LEAK: {leak}");

            PrintCapabilities(path);
            return !verdict.IsValid ? ProofLiveExitCodes.FAILED : leaks.Count > 0 ? ProofLiveExitCodes.ALARM : ProofLiveExitCodes.OK;
        }
        finally
        {
            if (!keep)
                File.Delete(path);
        }
    }

    #endregion

    #region Tools

    private void Print(ProofRuntimeDiagnosticsData d)
    {
        Output.WriteLine($"  controller  : {d.ControllerVersion}, platform {d.Platform}");
        Output.WriteLine($"  toolchains  : {(d.ToolchainsHeld.Count == 0 ? "none held" : string.Join(", ", d.ToolchainsHeld))}");
        Output.WriteLine($"  profiles    : {(d.ProfilesHeld.Count == 0 ? "none held" : string.Join(", ", d.ProfilesHeld))}");
        Output.WriteLine($"  memory      : {d.MemoryBytes / BYTES_PER_GIB:F1} GiB, {d.AvailableMemoryBytes / BYTES_PER_GIB:F1} GiB available" +
                         (d.CommitLimitBytes > 0 ? $"; commit {d.CommitChargedBytes / BYTES_PER_GIB:F1} of {d.CommitLimitBytes / BYTES_PER_GIB:F1} GiB" : ""));
        Output.WriteLine($"  disk        : {d.FreeDiskBytes / BYTES_PER_GIB:F1} GiB free");
        Output.WriteLine($"  sandbox     : {d.Sandbox}{(d.SandboxProblem.Length > 0 ? $" ({d.SandboxProblem})" : "")}");
        Output.WriteLine($"  degree      : {d.CheckDegree} Lean process(es) of a check at once ({d.DegreeReason})");
    }

    private void PrintCapabilities(string path)
    {
        if (Read(path) is not { } root)
        {
            Output.WriteLine("  (the capabilities are not JSON)");
            return;
        }

        Output.WriteLine($"  schema      : {Text(root, "schema")}, controller {Text(root, "controller")}, model {Text(root, "model")}");
        Output.WriteLine($"  trusted     : {Text(root, "trusted_machines")}");
        Output.WriteLine($"  profile     : {Text(root, "profiles", "check", "id")}, Lean {Text(root, "profiles", "check", "lean")}, Mathlib {Text(root, "profiles", "check", "mathlib")}, " +
                         $"asset {Text(root, "profiles", "check", "asset_bytes")} bytes");
        var kernels = At(root, "kernels");
        if (kernels.ValueKind == JsonValueKind.Array)
            Output.WriteLine($"  kernels     : {string.Join("; ", kernels.EnumerateArray().Select(kernel => $"{Text(kernel, "name")} {Text(kernel, "version")} ({Text(kernel, "verification")})"))}");

        Output.WriteLine($"  ceilings    : check {Counts(root, "ceilings", "check")}; replay {Counts(root, "ceilings", "replay")}");
        Output.WriteLine($"  platforms   : {string.Join(", ", Strings(root, "platforms"))}; benchmark unit {Text(root, "benchmark_unit")}");

        var pool = At(root, "pool");
        Output.WriteLine(pool.ValueKind != JsonValueKind.Object
            ? "  pool        : (the server did not say)"
            : $"  pool        : {Text(pool, "nodes")} node(s); by the profile they were measured on: {Counts(pool, "with_profile")}");
    }

    #endregion

    #region Properties

    private TextWriter Output => m_session.Output;

    #endregion
}
