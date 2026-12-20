using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// What the rig's nodes do in a run: each node's platform and behaviour, the labels of a frame on a platform, and a log
/// of every answer they gave, which the test reads (the host never does). A test sets <see cref="Current"/> before it
/// runs a script: the stand-in of Render's node activity and the nodes manager read it, in this process.
/// </summary>
internal sealed class VisionRigScenario
{
    #region Fields

    private readonly ConcurrentDictionary<(int Node, int FirstFrame), int> m_answered = new();

    private readonly ConcurrentDictionary<int, int> m_misbehaved = new();

    private readonly ConditionalWeakTable<RenderAnnotatedBatchData, object> m_lost = new();

    #endregion

    #region Functions

    /// <summary>A scenario of honest nodes.</summary>
    /// <param name="platforms">The platform of each node.</param>
    /// <returns>The scenario.</returns>
    public static VisionRigScenario Honest(params int[] platforms)
    {
        return new VisionRigScenario { Nodes = [.. platforms.Select(VisionRigNodeSpec.Honest)] };
    }

    /// <summary>What a node does with a chunk it is given now: its behaviour while it lasts, honest afterwards.</summary>
    /// <param name="node">The node.</param>
    /// <param name="firstFrame">The chunk's first frame.</param>
    /// <returns>One of <see cref="VisionRigBehaviours"/>.</returns>
    public string BehaviourOf(int node, int firstFrame)
    {
        var spec = Nodes[node];
        var before = m_answered.AddOrUpdate((node, firstFrame), 1, (_, count) => count + 1) - 1;
        if (spec.Behaviour is VisionRigBehaviours.HONEST or VisionRigBehaviours.TWICE || (spec.FirstPerChunk && before > 0))
            return VisionRigBehaviours.HONEST;

        return Misbehave(node, spec) ? spec.Behaviour : VisionRigBehaviours.HONEST;
    }

    /// <summary>Whether a node that answers twice does so in this share (once while its behaviour lasts).</summary>
    /// <param name="node">The node.</param>
    /// <returns>True when it does.</returns>
    public bool AnswersTwice(int node)
    {
        var spec = Nodes[node];
        return spec.Behaviour == VisionRigBehaviours.TWICE && Misbehave(node, spec);
    }

    /// <summary>Marks an answer as lost on the way back.</summary>
    /// <param name="result">The answer.</param>
    public void Lose(RenderAnnotatedBatchData result)
    {
        m_lost.AddOrUpdate(result, new object());
    }

    /// <summary>Whether an answer is lost on the way back.</summary>
    /// <param name="result">The answer.</param>
    /// <returns>True when it is.</returns>
    public bool IsLost(RenderAnnotatedBatchData result)
    {
        return m_lost.TryGetValue(result, out _);
    }

    /// <summary>The labels of a frame on a platform: the scenario's own, or the rig's frames.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="platform">The platform.</param>
    /// <returns>The labels, row-major.</returns>
    public int[] LabelsOf(int frame, int platform)
    {
        return Labels?.Invoke(frame, platform) ?? VisionRigFrames.Labels(frame, platform);
    }

    private bool Misbehave(int node, VisionRigNodeSpec spec)
    {
        while (true)
        {
            var done = m_misbehaved.GetOrAdd(node, 0);
            if (done >= spec.Times)
                return false;
            if (m_misbehaved.TryUpdate(node, done + 1, done))
                return true;
        }
    }

    #endregion

    #region Properties

    /// <summary>The scenario of the run the rig is running.</summary>
    public static VisionRigScenario Current { get; set; } = Honest(0, 0, 0);

    /// <summary>The nodes, by their index in the rig.</summary>
    public required IReadOnlyList<VisionRigNodeSpec> Nodes { get; init; }

    /// <summary>The labels of a frame on a platform, when the scenario has its own; null for the rig's frames.</summary>
    public Func<int, int, int[]>? Labels { get; init; }

    /// <summary>The template's inventory, as <c>Render.ValidateBlend</c> writes it, which the rig answers in its place (<see cref="WitActivityAdapterRigValidateBlend"/>).</summary>
    public string Inventory { get; init; } = VisionRigFrames.Inventory();

    /// <summary>Every answer the nodes gave, in the order they gave them.</summary>
    public ConcurrentQueue<VisionRigAnswer> Answers { get; } = new();

    #endregion
}
