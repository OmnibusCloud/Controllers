using System.Diagnostics;
using System.Globalization;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Tests.Replay.Real;

/// <summary>
/// The structural pre-check of a packed export in a process of its own, for a measurement of what it
/// costs: it reads the export once, as a node does, and writes one line with the verdict, the counts,
/// the axioms used, the seconds and the process's own peak resident memory.
/// <code>
/// dotnet OutWit.Controller.AI.Proof.Tests.dll precheck EXPORT.zst BYTES LEAN GITHASH THEOREM,...
/// </code>
/// </summary>
internal static class ProofPrecheckHost
{
    #region Constants

    /// <summary>What the line starts with.</summary>
    public const string LINE = "PRECHECK";

    #endregion

    #region Functions

    /// <summary>Runs the pre-check.</summary>
    /// <param name="arguments">The arguments, the program's name first.</param>
    /// <returns>0: the export was accepted; 1: it was refused.</returns>
    public static Task<int> RunAsync(string[] arguments)
    {
        var expectations = new ProofExportExpectations
        {
            Bytes = long.Parse(arguments[2], CultureInfo.InvariantCulture),
            Lean = arguments[3],
            LeanGithash = arguments[4],
            Theorems = [.. arguments[5].Split(',', StringSplitOptions.RemoveEmptyEntries)]
        };

        var watch = Stopwatch.StartNew();
        using var blob = File.OpenRead(arguments[1]);
        var verdict = ProofExportZstd.Check(blob, expectations);
        var seconds = watch.Elapsed.TotalSeconds;
        using var process = Process.GetCurrentProcess();
        process.Refresh();

        Console.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{LINE} verdict={verdict.Verdict} lines={verdict.Lines} names={verdict.Names} expressions={verdict.Expressions} constants={verdict.Constants} "
            + $"bytes={verdict.Bytes} axioms={string.Join(',', verdict.AxiomsUsed ?? [])} seconds={seconds:F1} peak={process.PeakWorkingSet64}"));
        Console.Out.Flush();
        return Task.FromResult(verdict.IsAccepted ? 0 : 1);
    }

    #endregion
}
