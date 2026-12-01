using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// One item through Lean: its text written to its folder, a fresh <c>lean</c> process of the
/// toolchain started on it (<c>--json</c>, <c>-DElab.async=false</c> so that a command's
/// heartbeats are counted on its own thread, no budget on the command line: the text sets it)
/// with a cleared environment, under the item's caps on the whole process tree, its messages
/// read, and the verdict made of them.
/// </summary>
internal static class ProofLeanRun
{
    #region Constants

    private const string JSON = "--json";
    private const string SINGLE_THREAD = "-DElab.async=false";

    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false);

    #endregion

    #region Functions

    /// <summary>
    /// Runs one item.
    /// </summary>
    /// <param name="setup">The toolchain and the search path.</param>
    /// <param name="item">The item.</param>
    /// <param name="token">Cancels the run: the process tree is ended, and the result says so.</param>
    /// <returns>The verdict and the execution.</returns>
    /// <exception cref="ArgumentNullException">The setup or the item is null.</exception>
    /// <exception cref="IOException">The item's text could not be written to its folder.</exception>
    public static ProofCheckResult Check(ProofLeanSetup setup, ProofLeanItem item, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(item);

        Directory.CreateDirectory(item.Folder);
        File.WriteAllText(Path.Combine(item.Folder, ProofLeanItem.FILE_NAME), item.Assembly.Text, UTF8);

        var nonce = RandomNumberGenerator.GetHexString(32, lowercase: true);
        var output = new ProofLeanOutput(item.Assembly.Report.First);
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = setup.Lean,
            Arguments = [JSON, SINGLE_THREAD, ProofLeanItem.FILE_NAME],
            Folder = item.Folder,
            Environment = ProofLeanEnvironment.For(setup, item.Folder, nonce),
            WallCap = item.HardCap + ProofLeanItem.GRACE,
            MemoryCap = item.MemoryCap
        }, output, token);

        return ProofCheckClassifier.Classify(item, process, output, nonce);
    }

    #endregion
}
