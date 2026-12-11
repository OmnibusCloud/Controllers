namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// The answers a chunk's settlement starts from (<see cref="VisionRulings.First"/>): the main fan-out's, with the
/// repair round's when that one answered; whether two of them came back bound within one fan-out (Grid keeps the
/// copies of one item on different machines within a call, never across calls); and whether a fan-out of them
/// gave the chunk more answers than it asked for.
/// </summary>
/// <param name="Copies">The answers.</param>
/// <param name="TwoMachines">Whether two of them are two machines.</param>
/// <param name="Surplus">Whether a fan-out gave more answers than it asked for.</param>
internal sealed record VisionFirstAnswers(IReadOnlyList<VisionCopy> Copies, bool TwoMachines, bool Surplus);
