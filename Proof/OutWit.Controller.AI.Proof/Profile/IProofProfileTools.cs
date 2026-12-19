using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The programs of a toolchain that a preparation runs.
/// </summary>
internal interface IProofProfileTools
{
    #region Functions

    /// <summary>
    /// Unpacks files of Mathlib's cache into a folder.
    /// </summary>
    /// <param name="toolchain">The toolchain.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="packed">The packed files, by their paths from the folder.</param>
    /// <param name="token">Ends the program and its whole tree.</param>
    /// <returns>How it went.</returns>
    ProofProfileToolRun Unpack(ProofLeanSetup toolchain, string folder, IReadOnlyList<string> packed, CancellationToken token);

    /// <summary>
    /// Builds the controller's own Lean module into a folder: its source and the compiled module.
    /// </summary>
    /// <param name="toolchain">The toolchain.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="token">Ends the program and its whole tree.</param>
    /// <returns>How it went.</returns>
    ProofProfileToolRun BuildModule(ProofLeanSetup toolchain, string folder, CancellationToken token);

    /// <summary>
    /// Builds the read-eval-print loop from its sources.
    /// </summary>
    /// <param name="toolchain">The toolchain.</param>
    /// <param name="source">The folder of the sources; the build writes into it.</param>
    /// <param name="home">A folder of the build's own: its home and its temporary folder.</param>
    /// <param name="program">Where the built program goes.</param>
    /// <param name="token">Ends the program and its whole tree.</param>
    /// <returns>How it went.</returns>
    ProofProfileToolRun BuildLoop(ProofLeanSetup toolchain, string source, string home, string program, CancellationToken token);

    /// <summary>
    /// Builds the program the comparator asks from its sources.
    /// </summary>
    /// <param name="toolchain">The toolchain.</param>
    /// <param name="source">The folder of the sources; the build writes into it.</param>
    /// <param name="home">A folder of the build's own: its home and its temporary folder.</param>
    /// <param name="program">Where the built program goes.</param>
    /// <param name="token">Ends the program and its whole tree.</param>
    /// <returns>How it went.</returns>
    ProofProfileToolRun BuildWhich(ProofLeanSetup toolchain, string source, string home, string program, CancellationToken token);

    /// <summary>
    /// Builds the program of the statement check from its sources.
    /// </summary>
    /// <param name="toolchain">The toolchain.</param>
    /// <param name="source">The folder of the sources; the build writes into it.</param>
    /// <param name="home">A folder of the build's own: its home and its temporary folder.</param>
    /// <param name="program">Where the built program goes.</param>
    /// <param name="token">Ends the program and its whole tree.</param>
    /// <returns>How it went.</returns>
    ProofProfileToolRun BuildStatementCheck(ProofLeanSetup toolchain, string source, string home, string program, CancellationToken token);

    #endregion
}
