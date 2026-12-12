using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// The export of an accepted declaration, which other machines judge against the challenge's
/// export: the toolchain's exporter over the item's compiled module, asked for the theorem, the
/// permitted axioms and the kernel's primitives with the quotient's four constants, as the
/// toolchain's own comparator exports them, and in its order (<see cref="Targets"/>); its SHA-256
/// and size; the structural pre-check on it (<see cref="ProofLeanExport"/>).
/// <para>
/// On the fresh path the item's own run writes its compiled module (<see cref="Written"/>). A
/// pooled process cannot: the read-eval-print loop keeps what an item declared in its memory, and
/// what it can write to disk (its pickle of an environment) is its own record of the session, not
/// a module the exporter can import. So an item a pooled process accepted is run once more, alone,
/// in a fresh process that writes its module, and exported from that (<see cref="Again"/>): the
/// text is the same bytes, and the export the same bytes as the fresh path's. The run again must
/// accept the item too, or there is no export.
/// </para>
/// <para>
/// The run again has the pool's bounds (<see cref="ModuleRun"/>): the profile's import under the
/// pool's import cap, the item under its hard cap, as the pooled process that accepted it had them.
/// A run again, and an exporter, that the machine ended rather than the item (a profile it could
/// not read, an exit or a signal no text gives) is run once more (<see cref="ProofLeanRetry"/>): an
/// acceptance without its export is one no other machine can repeat.
/// </para>
/// </summary>
internal static class ProofCheckExports
{
    #region Constants

    /// <summary>The quotient's four constants, exported first when <c>Quot.sound</c> is permitted, as the comparator does.</summary>
    public static readonly IReadOnlyList<string> QUOTIENT = ["Quot", "Quot.mk", "Quot.lift", "Quot.ind"];

    /// <summary>The standard axioms, in the order the comparator's configuration of the check names them.</summary>
    public static readonly IReadOnlyList<string> STANDARD_AXIOMS = ["propext", "Quot.sound", "Classical.choice"];

    /// <summary>
    /// The constants the kernel itself knows (Lean 4.36.0, the comparator's list): an export must
    /// carry them, since the kernel gives no guarantee when another definition stands under such a
    /// name.
    /// </summary>
    public static readonly IReadOnlyList<string> PRIMITIVES =
    [
        "Nat.add", "Nat.sub", "Nat.mul", "Nat.pow", "Nat.gcd", "Nat.div", "Nat.mod", "Nat.beq", "Nat.ble", "Nat.land", "Nat.lor", "Nat.xor",
        "Nat.shiftLeft", "Nat.shiftRight", "String.ofList", "Char.ofNat", "List", "eagerReduce", "Nat", "String", "String.mk", "Char",
        "optParam", "autoParam", "semiOutParam", "outParam"
    ];

    private const string QUOT_SOUND = "Quot.sound";

    #endregion

    #region Functions

    /// <summary>
    /// The constants an export is asked for, in order: the quotient's four when <c>Quot.sound</c> is
    /// permitted, the theorem, the permitted axioms (the standard three in their order, then the
    /// others by name), the kernel's primitives.
    /// </summary>
    /// <param name="theorem">The theorem, by its full name.</param>
    /// <param name="permitted">The permitted axioms.</param>
    /// <returns>The constants.</returns>
    /// <exception cref="ArgumentNullException">The theorem or the axioms are null.</exception>
    public static IReadOnlyList<string> Targets(string theorem, IReadOnlySet<string> permitted)
    {
        ArgumentNullException.ThrowIfNull(theorem);
        ArgumentNullException.ThrowIfNull(permitted);

        var targets = new List<string>();
        if (permitted.Contains(QUOT_SOUND))
            targets.AddRange(QUOTIENT);

        targets.Add(theorem);
        targets.AddRange(STANDARD_AXIOMS.Where(permitted.Contains));
        targets.AddRange(permitted.Where(axiom => !STANDARD_AXIOMS.Contains(axiom)).Order(StringComparer.Ordinal));
        targets.AddRange(PRIMITIVES);
        return targets;
    }

    /// <summary>
    /// Exports an item whose own fresh run wrote its compiled module and accepted it.
    /// </summary>
    /// <param name="setup">The toolchain and the search path.</param>
    /// <param name="item">The item, whose folder holds its compiled module.</param>
    /// <param name="result">The item's run.</param>
    /// <param name="admission">The admission the exporter takes its share from; null: the shared one.</param>
    /// <param name="token">Cancels the export.</param>
    /// <returns>The export, or why there is none.</returns>
    /// <exception cref="ArgumentNullException">The setup, the item or the result is null.</exception>
    public static ProofLeanExportResult Written(ProofLeanSetup setup, ProofLeanItem item, ProofCheckResult result, ProofDegreeAdmission? admission = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(result);

        if (result.Verdict != ProofCheckVerdict.Accepted || result.Name.Length == 0)
            return NotAccepted(setup, item, result);

        return ProofLeanExport.Run(setup, new ProofLeanExportRequest
        {
            Folder = item.Folder,
            Module = ProofLeanRun.MODULE,
            Targets = Targets(result.Name, item.PermittedAxioms),
            Theorem = result.Name,
            Lean = result.Lean.Length > 0 ? result.Lean : null,
            MemoryCap = item.MemoryCap
        }, admission, token);
    }

    /// <summary>
    /// Runs an item again in a fresh process that writes its compiled module, and exports it when
    /// that run accepts it: the way of the pool path, whose processes write no module. A run the
    /// machine ended is run once more (<see cref="ProofLeanRetry"/>).
    /// </summary>
    /// <param name="setup">The toolchain and the search path.</param>
    /// <param name="item">The item; its folder is written.</param>
    /// <param name="admission">The admission the run and the exporter take their shares from, one after the other; null: the shared one.</param>
    /// <param name="token">Cancels the run and the export.</param>
    /// <returns>The export, or why there is none, with the run again.</returns>
    /// <exception cref="ArgumentNullException">The setup or the item is null.</exception>
    /// <exception cref="IOException">The item's text could not be written to its folder.</exception>
    public static ProofLeanExportResult Again(ProofLeanSetup setup, ProofLeanItem item, ProofDegreeAdmission? admission = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(item);

        var gate = admission ?? ProofDegreeAdmission.Shared;
        var again = ModuleRun(item);
        var run = ProofLeanRetry.Run(() => ProofLeanRun.Check(setup, again, token, module: true, gate), ProofLeanRetry.IsEndedByMachine, gate, token);
        var export = Written(setup, again, run, gate, token);
        return new ProofLeanExportResult
        {
            Outcome = export.Outcome,
            Reason = export.Reason,
            Path = export.Path,
            Sha256 = export.Sha256,
            Bytes = export.Bytes,
            Precheck = export.Precheck,
            Seconds = export.Seconds,
            PeakMemory = export.PeakMemory,
            Check = run
        };
    }

    /// <summary>
    /// The item as the run again of a pooled acceptance, which writes its module, takes it: under the pool's own
    /// bounds, the profile's import under the pool's import cap and the item under its hard cap. A fresh process
    /// imports the profile before the item, and on a slow machine the import alone outlasted the hard cap: the
    /// accepted item lost its export.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The item for that run.</returns>
    /// <exception cref="ArgumentNullException">The item is null.</exception>
    public static ProofLeanItem ModuleRun(ProofLeanItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new ProofLeanItem
        {
            Folder = item.Folder,
            Assembly = item.Assembly,
            ImportLines = item.ImportLines,
            HardCap = item.HardCap,
            ImportCap = ProofPoolOptions.DEFAULT_IMPORT_CAP,
            MemoryCap = item.MemoryCap,
            PermittedAxioms = item.PermittedAxioms,
            AllowNative = item.AllowNative
        };
    }

    #endregion

    #region Tools

    private static ProofLeanExportResult NotAccepted(ProofLeanSetup setup, ProofLeanItem item, ProofCheckResult result)
    {
        if (result.Execution == ProofCheckExecution.Cancelled)
            return new ProofLeanExportResult { Outcome = ProofLeanExportOutcome.Cancelled };

        var reason = result.Verdict == ProofCheckVerdict.Accepted
            ? "the run that wrote the module named no theorem"
            : $"the run that wrote the module did not accept the item: {ProofCheckWords.Of(result.Verdict)}, {ProofCheckWords.Of(result.Execution)}";
        return new ProofLeanExportResult
        {
            Outcome = ProofLeanExportOutcome.Failed,
            Reason = ProofCheckMessages.Normalise(reason, ProofCheckRoots.For(setup, item.Folder, item.Folder))
        };
    }

    #endregion
}
