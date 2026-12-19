using System.ComponentModel;
using System.Diagnostics;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Node.Real;

/// <summary>
/// A node of the build server: the folder whose temp storage holds the store the workflow prepared, what the
/// controller has of it, and which of its processes run.
/// </summary>
internal static class ProofNodeReal
{
    #region Constants

    /// <summary>The tests that need the toolchain and no library: on every platform.</summary>
    public const string SMALL = "LeanNodeSmall";

    /// <summary>The golden package: on the platforms whose build runner holds the profile in memory.</summary>
    public const string GOLDEN = "LeanNodeGolden";

    /// <summary>A whole run by its script: on Linux, whose documents are kept.</summary>
    public const string RUN = "LeanNodeRun";

    /// <summary>The variable that names the folder.</summary>
    public const string ROOT_VARIABLE = "PROOF_NODE_ROOT";

    #endregion

    #region Functions

    /// <summary>
    /// The engine over the node the workflow prepared. Ignores the test on a developer's machine, where there
    /// is none.
    /// </summary>
    /// <param name="nodes">The in-process nodes of the engine: all of them are the one machine.</param>
    /// <returns>The engine.</returns>
    public static ProofEngineRig Require(int nodes = ProofEngineRig.NODES)
    {
        var root = Environment.GetEnvironmentVariable(ROOT_VARIABLE);
        if (string.IsNullOrEmpty(root))
        {
            var message = $"A node is prepared on the build server alone ({ROOT_VARIABLE}).";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(message);

            Assert.Ignore(message);
        }

        Assert.That(Directory.Exists(StoreOf(root!)), Is.True, "the workflow prepared the store where the node looks for it");
        return new ProofEngineRig(root!, nodes);
    }

    /// <summary>What the controller has of the node.</summary>
    /// <param name="engine">The engine.</param>
    /// <returns>The node the activities go through.</returns>
    public static ProofNode NodeOf(ProofEngineRig engine)
    {
        return ProofNode.Of(new ProofTestServices((typeof(IWitTempStorage), engine.Temp)), engine.Log);
    }

    /// <summary>The node's processes that run now: every program started from its store.</summary>
    /// <param name="engine">The engine.</param>
    /// <returns>Their names.</returns>
    public static List<string> Running(ProofEngineRig engine)
    {
        var store = StoreOf(engine.Root);
        var running = new List<string>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (process.MainModule?.FileName is { } file && Path.GetFullPath(file).StartsWith(Path.GetFullPath(store), StringComparison.OrdinalIgnoreCase))
                        running.Add(process.ProcessName);
                }
                catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
                {
                    // a process of the system's, or one that ended while it was asked
                }
            }
        }

        return running;
    }

    private static string StoreOf(string root)
    {
        return Path.Combine(ProofEngineRig.TempOf(root), ProofProfileRootTemp.NAME);
    }

    #endregion
}
