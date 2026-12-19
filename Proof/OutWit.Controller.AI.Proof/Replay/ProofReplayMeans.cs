using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What a machine can put around the process tree of a verification, as its probes found it: on
/// Linux our bubblewrap (the sandbox) and a systemd scope of the user's (the caps of the whole
/// tree by the kernel); on Windows a Job Object and on macOS the process group, which need no
/// probe. Where a means is missing, its problem says why in fixed words, never a path or a name of
/// the machine; the tree then runs under what is left (the caps alone, held by a sampled kill).
/// </summary>
internal sealed class ProofReplayMeans
{
    #region Constants

    /// <summary>Why there is no sandbox on Windows and macOS.</summary>
    public const string LINUX_ONLY = "the controller's sandbox runs on Linux only: here the tree of a verification runs under its caps alone";

    /// <summary>How the caps hold on Windows.</summary>
    public const string JOB_OBJECT = "the caps hold the whole tree in a Job Object: its commit, and the machine's free commit above its floor";

    /// <summary>How the caps hold on macOS.</summary>
    public const string PROCESS_GROUP = "the caps hold the whole tree by a sampled kill of its process group";

    #endregion

    #region Functions

    /// <summary>The words the diagnostics give: why there is no sandbox, and how the caps hold where they are not a scope's; empty when the sandbox and the scope are both there.</summary>
    /// <returns>The words.</returns>
    public string Problem()
    {
        var words = new List<string>();
        if (BwrapProblem.Length > 0)
            words.Add(BwrapProblem);

        if (ScopeProblem.Length > 0)
            words.Add(ScopeProblem);

        return string.Join("; ", words);
    }

    #endregion

    #region Properties

    /// <summary>The bubblewrap program when it starts a tree here; empty otherwise.</summary>
    public string Bwrap { get; init; } = "";

    /// <summary>Why bubblewrap does not hold the tree here, in fixed words; empty when it does.</summary>
    public string BwrapProblem { get; init; } = "";

    /// <summary>The program that starts a systemd scope, when the user can start one that holds its memory; empty otherwise.</summary>
    public string SystemdRun { get; init; } = "";

    /// <summary>Why the caps are not a systemd scope's here, and how they hold instead, in fixed words; empty when they are.</summary>
    public string ScopeProblem { get; init; } = "";

    /// <summary>The sandbox word a copy states: <c>bwrap</c> or <c>none</c>.</summary>
    public string Sandbox => Bwrap.Length > 0 ? ProofResultWords.BWRAP : ProofResultWords.NONE;

    /// <summary>Whether the tree runs in a systemd scope.</summary>
    public bool Scope => SystemdRun.Length > 0;

    #endregion
}
