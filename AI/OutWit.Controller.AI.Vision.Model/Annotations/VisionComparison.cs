namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// How two copies of one frame compare (<see cref="VisionRowComparison.Compare"/>), with the measures
/// the tolerance rule is read from. A pair whose digests are equal, or whose statuses or sizes differ,
/// is not measured.
/// </summary>
/// <param name="Agree"><c>digest</c>, <c>tolerance</c> or <c>differ</c> (<see cref="VisionRowComparison.RESULTS"/>).</param>
/// <param name="Measured">Whether the masks were compared, and the measures below are theirs.</param>
/// <param name="ObjectsDiffer">The <c>pass_index</c> values one copy has and the other does not.</param>
/// <param name="PixelsDiffer">The pixels whose label differs.</param>
/// <param name="Limit">The most pixels that may differ: max(4, boundary pixels / 1000).</param>
/// <param name="BoundaryPixels">The boundary pixels of the copy that has fewer.</param>
/// <param name="OffBoundaryInOne">Differing pixels that are not on a boundary in both copies.</param>
/// <param name="OffBoundaryInBoth">Differing pixels on a boundary in neither copy.</param>
/// <param name="CountDelta">The largest difference of an object's pixel count, over the objects both copies have.</param>
/// <param name="BoxDelta">The largest difference of a box coordinate, over the objects both copies have.</param>
public sealed record VisionComparison(
    string Agree,
    bool Measured,
    int ObjectsDiffer,
    long PixelsDiffer,
    long Limit,
    long BoundaryPixels,
    long OffBoundaryInOne,
    long OffBoundaryInBoth,
    long CountDelta,
    long BoxDelta);
