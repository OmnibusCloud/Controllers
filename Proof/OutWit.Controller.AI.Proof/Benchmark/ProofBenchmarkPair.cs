using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// The two exports the confirmations of the benchmark judge: a theorem stated with a hole, and its proof, over what
/// Lean itself carries and no library. They are made with the toolchain alone, so a machine that can hold a comparator
/// and not the profile measures itself with them, and nothing is fetched for it. The theorem says what Lean's own
/// tree map gives for a key after an insertion, which rests on the proofs that a tree stays balanced and ordered: the
/// exports are of 32 and 22 MB, as a run's are at the median (30 and 20), so what a confirmation costs (two exports
/// unpacked and read, every declaration of the proof checked by Lean's kernel) is measured, and not the start of a
/// program.
/// </summary>
internal sealed class ProofBenchmarkPair
{
    #region Constants

    /// <summary>The theorem's name.</summary>
    public const string THEOREM = "bench_confirm";

    /// <summary>The statement with a hole.</summary>
    public const string CHALLENGE = STATEMENT + "by sorry\n";

    /// <summary>The statement with its proof.</summary>
    public const string SOLUTION = STATEMENT + "Std.TreeMap.getElem?_insert\n";

    private const string STATEMENT = "import Std.Data.TreeMap\n\ntheorem " + THEOREM
                                     + " (t : Std.TreeMap Nat Nat) (k a v : Nat) : (t.insert k v)[a]? = if compare k a = .eq then some v else t[a]? := ";
    private const string MODULE = "pair";
    private const string SOURCE = MODULE + ".lean";
    private const string COMPILED = MODULE + ".olean";

    private static readonly TimeSpan CAP = TimeSpan.FromMinutes(5);
    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false);

    #endregion

    #region Functions

    /// <summary>
    /// Compiles the two texts and exports their theorems. Each program takes a comparator's share of the
    /// machine, which is more than it holds without a library.
    /// </summary>
    /// <param name="setup">The toolchain.</param>
    /// <param name="folder">The folder the two are made in.</param>
    /// <param name="admission">What each program takes its share from.</param>
    /// <param name="token">Cancels it.</param>
    /// <returns>The pair, or what failed.</returns>
    /// <exception cref="OperationCanceledException">It was cancelled; nothing of it runs any more.</exception>
    /// <exception cref="IOException">The texts could not be written.</exception>
    public static ProofBenchmarkPair Make(ProofLeanSetup setup, string folder, ProofDegreeAdmission admission, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(admission);

        var challenge = Export(setup, Path.Combine(folder, "challenge"), CHALLENGE, admission, token, out var problem);
        if (challenge == null)
            return new ProofBenchmarkPair { Problem = "the challenge: " + problem };

        var solution = Export(setup, Path.Combine(folder, "solution"), SOLUTION, admission, token, out problem);
        return solution == null
            ? new ProofBenchmarkPair { Problem = "the solution: " + problem }
            : new ProofBenchmarkPair { Challenge = challenge, Solution = solution };
    }

    /// <summary>
    /// The confirmation of the pair.
    /// </summary>
    /// <param name="folder">The confirmation's own folder.</param>
    /// <returns>The request.</returns>
    /// <exception cref="InvalidOperationException">There is no pair.</exception>
    public ProofConfirmRequest Request(string folder)
    {
        var solution = Solution ?? throw new InvalidOperationException("There is no pair to confirm.");
        var challenge = Challenge ?? throw new InvalidOperationException("There is no pair to confirm.");
        var key = Convert.ToHexStringLower(SHA256.HashData(UTF8.GetBytes(CHALLENGE)));
        return new ProofConfirmRequest
        {
            Folder = folder,
            Theorem = THEOREM,
            ChallengeKey = key,
            Solution = solution,
            Challenge = challenge,
            ChallengeExportKey = ProofConfirmPolicy.STANDARD.ChallengeExportKey(key),
            Lean = ProofProfilePins.LEAN_VERSION,
            MemoryCap = ProofConfirmRequest.CapOf(solution.Bytes + challenge.Bytes)
        };
    }

    #endregion

    #region Tools

    private static ProofConfirmExport? Export(ProofLeanSetup setup, string folder, string text, ProofDegreeAdmission admission, CancellationToken token, out string problem)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, SOURCE), text, UTF8);
        File.Delete(Path.Combine(folder, COMPILED));

        problem = Compile(setup, folder, admission, token);
        token.ThrowIfCancellationRequested();
        if (problem.Length > 0)
            return null;

        var export = ProofLeanExport.Run(setup, new ProofLeanExportRequest
        {
            Folder = folder,
            Module = MODULE,
            Targets = ProofCheckExports.Targets(THEOREM, ProofConfirmPolicy.STANDARD.Set),
            Theorem = THEOREM,
            Lean = ProofProfilePins.LEAN_VERSION,
            WallCap = CAP,
            MemoryCap = ProofConfirmRequest.LEAST_CAP,
            Share = ProofConfirmRequest.LEAST_SHARE
        }, admission, token);

        token.ThrowIfCancellationRequested();
        problem = export.IsExported ? "" : "it was not exported: " + export.Reason;
        return export.IsExported ? new ProofConfirmExport { Path = export.Path, Sha256 = export.Sha256, Bytes = export.Bytes } : null;
    }

    /// <summary>Compiles the text beside it; what Lean said when it did not, and empty when it did.</summary>
    private static string Compile(ProofLeanSetup setup, string folder, ProofDegreeAdmission admission, CancellationToken token)
    {
        using var share = admission.Enter(ProofConfirmRequest.LEAST_SHARE, token);
        if (!share.IsAdmitted)
            return "the machine cannot hold Lean: " + share.Reason;

        var lines = new ProofLeanPreludeLines();
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = setup.Lean,
            Arguments = ["-o", COMPILED, SOURCE],
            Folder = folder,
            Environment = ProofLeanEnvironment.For(new ProofLeanSetup { Root = setup.Root }, folder, ""),
            WallCap = CAP,
            MemoryCap = ProofConfirmRequest.LEAST_CAP
        }, lines, token);

        return process.Ending == ProofProcessEnding.Exited && process.ExitCode == 0 && File.Exists(Path.Combine(folder, COMPILED))
            ? ""
            : "it did not compile: " + ProofCheckMessages.Normalise(process.StartError + lines.Text + process.ErrorTail, ProofCheckRoots.For(setup, folder, folder));
    }

    #endregion

    #region Properties

    /// <summary>The challenge's export; null when there is no pair.</summary>
    public ProofConfirmExport? Challenge { get; init; }

    /// <summary>The proof's export; null when there is no pair.</summary>
    public ProofConfirmExport? Solution { get; init; }

    /// <summary>Why there is no pair, without a folder of the machine; empty when there is one.</summary>
    public string Problem { get; init; } = "";

    #endregion
}
