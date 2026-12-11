using System.Text.Json;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// One pair of the tolerance vectors.
/// </summary>
/// <param name="Name">What the pair shows.</param>
/// <param name="A">One copy's row line.</param>
/// <param name="B">The other's.</param>
/// <param name="Python">What <c>annotations.compare_rows</c> said: <c>agree</c>, and the measures when it compared the masks.</param>
internal sealed record VisionTolerancePair(string Name, string A, string B, JsonElement Python);
