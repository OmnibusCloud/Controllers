using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// One count by word: a word of a closed list and how many times it was met. A list of these is a count
/// by word, in its list's order, every word of the list named (0 when it was not met).
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionCountData : ModelBase
{
    #region Functions

    /// <summary>Makes a count.</summary>
    /// <param name="name">The word.</param>
    /// <param name="count">How many times.</param>
    /// <returns>The count.</returns>
    public static VisionCountData Of(string name, long count)
    {
        return new VisionCountData { Name = name, Count = count };
    }

    /// <summary>
    /// A count by word over a closed list: every word of the list, in its order, with how many of the
    /// items have it.
    /// </summary>
    /// <param name="words">The list.</param>
    /// <param name="items">The words met, once an item.</param>
    /// <returns>The counts.</returns>
    /// <exception cref="ArgumentException">A word met is not in the list.</exception>
    public static List<VisionCountData> By(IReadOnlyList<string> words, IEnumerable<string> items)
    {
        var counts = words.ToDictionary(word => word, _ => 0L, StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (!counts.ContainsKey(item))
                throw new ArgumentException($"'{item}' is not a word of the list", nameof(items));
            counts[item]++;
        }

        return [.. words.Select(word => Of(word, counts[word]))];
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionCountData other)
            return false;

        return Name.Is(other.Name)
               && Count.Is(other.Count);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionCountData Clone()
    {
        return new VisionCountData { Name = Name, Count = Count };
    }

    #endregion

    #region Properties

    /// <summary>The word.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Name { get; set; } = "";

    /// <summary>How many times it was met.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public long Count { get; set; }

    #endregion
}
