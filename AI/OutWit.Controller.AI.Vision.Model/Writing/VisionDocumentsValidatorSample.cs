using System.Text.Json;
using static OutWit.Controller.AI.Vision.Model.Writing.VisionJsonRead;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>A line of <c>samples.jsonl</c> as the validator reads it: a member that is missing or of another kind reads as nothing.</summary>
/// <param name="Frame">The frame; 0 when the line has none.</param>
/// <param name="Status">Its status, or <see cref="VisionJsonRead.UNKNOWN"/>.</param>
/// <param name="Structural">The structural check it failed; null when the line has no word there.</param>
/// <param name="Shard">The shard that holds it; null when none does.</param>
/// <param name="Objects">Its objects; null when the line has no number there.</param>
/// <param name="Assurance">Its assurance, <c>null</c> or <see cref="VisionJsonRead.UNKNOWN"/>.</param>
internal sealed record VisionDocumentsValidatorSample(int Frame, string Status, string? Structural, string? Shard, int? Objects, string Assurance)
{
    #region Functions

    /// <summary>Reads a line.</summary>
    /// <param name="line">The line's value.</param>
    /// <returns>The sample.</returns>
    public static VisionDocumentsValidatorSample Of(JsonElement line)
    {
        var objects = Nullable(line, "objects");
        return new VisionDocumentsValidatorSample((int)Number(line, "frame"), Text(line, "status"), String(line, "structural"), String(line, "shard"),
            objects is { } count ? (int)count : null, Text(line, "assurance"));
    }

    #endregion
}
