namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// What <see cref="VisionImageArchiveChecker"/> found in an archive: nothing, or the word of the first
/// rule it breaks and the entry it was found in.
/// </summary>
/// <param name="Word">One of <see cref="VisionArchiveWords.ALL"/>; null when the archive holds.</param>
/// <param name="Entry">The name of the entry the rule was broken in, when it is one of the format's names; null otherwise.</param>
/// <param name="Entries">The entries read, in the archive's order, when the archive holds; empty otherwise.</param>
public sealed record VisionArchiveCheck(string? Word, string? Entry, IReadOnlyList<VisionArchiveEntry> Entries)
{
    /// <summary>Whether the archive holds.</summary>
    public bool Holds => Word == null;
}
