using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>What a node of the rig answered for a chunk, as the test sees it (the host never does).</summary>
/// <param name="Node">The node's index in the rig.</param>
/// <param name="FirstFrame">The first frame of the chunk it was given.</param>
/// <param name="Behaviour">What it did: one of <see cref="VisionRigBehaviours"/>.</param>
/// <param name="Result">What it returned.</param>
internal sealed record VisionRigAnswer(int Node, int FirstFrame, string Behaviour, RenderAnnotatedBatchData Result);
