using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// One item through Lean: its text written to its folder, a fresh <c>lean</c> process of the
/// toolchain started on it (<c>--json</c>, <c>-DElab.async=false</c> so that a command's
/// heartbeats are counted on its own thread, no budget on the command line: the text sets it;
/// more errors than Lean's own 100, <see cref="ERROR_LIMIT"/>) with a cleared environment,
/// under the item's caps on the whole process tree, its messages read, and the verdict made of
/// them. The process takes its share of the machine from the
/// admission before it starts, and gives it back when its tree has ended.
/// <para>
/// The process imports the profile before the item, and the two have caps of their own: the text is
/// written with a sign behind its import lines (<see cref="ProofLeanProbe.Signed"/>), which Lean answers
/// the moment the import has ended. Until then the import cap holds, and from then the item's hard cap
/// with its five seconds. An import that passes its cap leaves the item without a verdict for want of
/// the profile, never as one that ran out of its time.
/// </para>
/// <para>
/// Asked to, Lean also writes the text's compiled module beside it (<c>-o</c>), from which the
/// toolchain's exporter exports an accepted declaration (<see cref="ProofCheckExports"/>). The
/// module is named after the file (<see cref="MODULE"/>), as Lean names the module of every text it
/// reads from a file, so the run is the same with or without it; Lean writes it only when the text
/// gave no error.
/// </para>
/// </summary>
internal static class ProofLeanRun
{
    #region Constants

    /// <summary>The module an item's text is, by its file's name: the name its compiled module is imported by.</summary>
    public const string MODULE = "item";

    /// <summary>The compiled module of an item, in its folder, when Lean was asked to write it.</summary>
    public const string COMPILED = MODULE + ".olean";

    private const string JSON = "--json";
    private const string SINGLE_THREAD = "-DElab.async=false";

    /// <summary>
    /// The errors Lean may report before it stops the text. Its own limit of 100 ends the process before the report command:
    /// the row then names no axioms, while a pooled process, which has no such limit, names them, and two honest answers
    /// to one item differ. The most errors seen in a model's proof is 1,327; a limit is kept so that a flood of them ends
    /// below the output a process may write (<see cref="ProofProcessRequest.DEFAULT_OUTPUT_CAP"/>) with its verdict.
    /// Not as <c>weak.maxErrors</c>: Lean resolves that prefix for the elaborator alone and reports by the options as given,
    /// so the limit would stay 100. A toolchain without the option (it is there in Lean 4.35 and 4.36) refuses to start with it.
    /// </summary>
    private const string ERROR_LIMIT = "-DmaxErrors=10000";

    private const string OUTPUT = "-o";

    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false);

    #endregion

    #region Functions

    /// <summary>
    /// Runs one item.
    /// </summary>
    /// <param name="setup">The toolchain and the search path.</param>
    /// <param name="item">The item.</param>
    /// <param name="token">Cancels the run, also while it waits for its share: the process tree is ended, and the result says so.</param>
    /// <param name="module">Whether Lean writes the text's compiled module beside it (<see cref="COMPILED"/>).</param>
    /// <param name="admission">The admission the process takes its share from; null: <see cref="ProofDegreeAdmission.Shared"/>.</param>
    /// <returns>The verdict and the execution.</returns>
    /// <exception cref="ArgumentNullException">The setup or the item is null.</exception>
    /// <exception cref="ArgumentException">The item's text has no import lines.</exception>
    /// <exception cref="IOException">The item's text could not be written to its folder.</exception>
    public static ProofCheckResult Check(ProofLeanSetup setup, ProofLeanItem item, CancellationToken token = default, bool module = false, ProofDegreeAdmission? admission = null)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(item);

        Directory.CreateDirectory(item.Folder);
        File.WriteAllText(Path.Combine(item.Folder, ProofLeanItem.FILE_NAME), ProofLeanProbe.Signed(item.Assembly.Text, item.ImportLines), UTF8);
        if (module)
            File.Delete(Path.Combine(item.Folder, COMPILED));

        using var share = setup.EnterImport(admission ?? ProofDegreeAdmission.Shared, token);
        if (!share.IsAdmitted)
            return NotAdmitted(share);

        var nonce = RandomNumberGenerator.GetHexString(32, lowercase: true);
        var output = new ProofLeanOutput(item.Assembly.Report.First, ProofCheckRoots.For(setup, item.Folder, item.Folder));
        var arguments = module ? new[] { JSON, SINGLE_THREAD, ERROR_LIMIT, OUTPUT, COMPILED, ProofLeanItem.FILE_NAME } : [JSON, SINGLE_THREAD, ERROR_LIMIT, ProofLeanItem.FILE_NAME];
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = setup.Elaborator.Length > 0 ? setup.Elaborator : setup.Lean,
            Arguments = [.. setup.ElaboratorArguments, .. arguments],
            Folder = item.Folder,
            Environment = ProofLeanEnvironment.For(setup, item.Folder, nonce),
            SilenceCap = item.ImportCap,
            WallCap = item.WallCap,
            MemoryCap = item.MemoryCap,
            Watcher = share
        }, output, token);
        if (process.Ending == ProofProcessEnding.Silent)
            setup.Imports?.GiveUp();

        return ProofCheckClassifier.Classify(item, process, output, nonce);
    }

    /// <summary>
    /// The result of a run that never started: cancelled while it waited for its share, refused one
    /// because the machine can never hold a Lean process of the profile, or one of a package that begins
    /// no import any more. The last reads as an import that passed its cap: it is the same want of the
    /// machine's, and is not run again.
    /// </summary>
    /// <param name="share">What the admission answered.</param>
    /// <returns>The result: no verdict.</returns>
    public static ProofCheckResult NotAdmitted(ProofDegreeShare share)
    {
        ArgumentNullException.ThrowIfNull(share);

        var (execution, cause) = share.Outcome switch
        {
            ProofDegreeShareOutcome.Cancelled => (ProofCheckExecution.Cancelled, ProofCheckCause.None),
            ProofDegreeShareOutcome.GivenUp => (ProofCheckExecution.Timeout, ProofCheckCause.ProfileNotLoaded),
            _ => (ProofCheckExecution.Crashed, ProofCheckCause.NotAdmitted)
        };
        return new ProofCheckResult { Verdict = ProofCheckVerdict.Undetermined, Execution = execution, Cause = cause };
    }

    #endregion
}
