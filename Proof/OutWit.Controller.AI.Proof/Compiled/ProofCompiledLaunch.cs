using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// The start of a program of the compiled form (the revision's <c>leanexport</c> and <c>leanchecker</c>, the
/// program of the statement check). Their inputs are a stranger's compiled files, which Lean maps and trusts, so on
/// Linux they run as the full stage's verifications run (<see cref="ProofReplayLaunch"/>): inside our bubblewrap and,
/// where the probe found it, a systemd scope of the user's, by the same probe, with the same mark; bound read-only to
/// exactly what they read (the toolchain, the revision's library, the unpacked files, the exports), and writable only
/// in their own folder. Windows and macOS keep their caps on the tree as the process runner holds them.
/// </summary>
internal sealed class ProofCompiledLaunch
{
    #region Fields

    private readonly ProofReplayLaunch? m_launch;

    #endregion

    #region Constructors

    private ProofCompiledLaunch(ProofProcessRequest request, ProofReplayLaunch? launch, string sandbox)
    {
        Request = request;
        m_launch = launch;
        Sandbox = sandbox;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Makes the start of a program.
    /// </summary>
    /// <param name="means">What the machine puts around a tree, as the probe found it; null: nothing (a test's stand-in).</param>
    /// <param name="setup">The toolchain the program is of: bound read-only.</param>
    /// <param name="request">The program as it runs without a sandbox: its folder is the only one it may write.</param>
    /// <param name="reads">The other files and folders it reads, bound read-only.</param>
    /// <returns>The start.</returns>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    public static ProofCompiledLaunch Of(ProofReplayMeans? means, ProofLeanSetup setup, ProofProcessRequest request, IReadOnlyList<string> reads)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(reads);

        if (means == null || !OperatingSystem.IsLinux())
            return new ProofCompiledLaunch(request, null, ProofResultWords.NONE);

        var caps = new ProofCapsData { MemoryBytes = request.MemoryCap, WallSeconds = Math.Max(1, (long)Math.Ceiling(request.WallCap.TotalSeconds)) };
        // What lies in the program's own folder is bound with it, writable.
        var own = Path.GetFullPath(request.Folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var launch = ProofReplayLaunch.Of(means, setup, request.Folder, request.Program, request.Arguments, request.Environment, caps,
            reads: [.. reads.Where(path => path.Length > 0).Select(Path.GetFullPath).Where(path => !path.StartsWith(own, StringComparison.Ordinal)).Distinct(StringComparer.Ordinal)]);
        var made = launch.Request;
        return new ProofCompiledLaunch(new ProofProcessRequest
        {
            Program = made.Program,
            Arguments = made.Arguments,
            Folder = made.Folder,
            Environment = made.Environment,
            WallCap = request.WallCap,
            MemoryCap = made.MemoryCap,
            Meter = made.Meter,
            SampleEvery = request.SampleEvery,
            LineCap = request.LineCap,
            OutputCap = request.OutputCap,
            ErrorTail = request.ErrorTail,
            Input = request.Input,
            Watcher = request.Watcher
        }, launch, launch.Sandbox);
    }

    /// <summary>How the program ended, read with what the sandbox and the scope say of its start.</summary>
    /// <param name="result">The runner's record.</param>
    /// <returns>The record.</returns>
    public ProofProcessResult Read(ProofProcessResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return m_launch?.Read(result) ?? result;
    }

    #endregion

    #region Properties

    /// <summary>The program's start.</summary>
    public ProofProcessRequest Request { get; }

    /// <summary>The sandbox it runs in: <c>bwrap</c> or <c>none</c>.</summary>
    public string Sandbox { get; }

    #endregion
}
