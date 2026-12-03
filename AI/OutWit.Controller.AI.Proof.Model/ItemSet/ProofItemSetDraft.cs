namespace OutWit.Controller.AI.Proof.Model.ItemSet;

/// <summary>
/// What one line of an item set holds, field by field, before the order of the refusals is applied to
/// it: the fields it names, those it names twice, those whose value is not one the field takes, a name
/// that is no field, and the values that read.
/// </summary>
internal sealed class ProofItemSetDraft
{
    #region Functions

    /// <summary>Whether the line names a field, with a good value or a bad one.</summary>
    /// <param name="field">The field.</param>
    /// <returns>True when the line names it.</returns>
    public bool Has(ProofItemSetField field)
    {
        return (Seen & field) != 0;
    }

    /// <summary>Whether the line names a field once, with a value the field takes.</summary>
    /// <param name="field">The field.</param>
    /// <returns>True when the value is the row's.</returns>
    public bool Reads(ProofItemSetField field)
    {
        return Has(field) && ((Twice | Invalid) & field) == 0;
    }

    #endregion

    #region Properties

    /// <summary>Whether the line is no item at all: no valid UTF-8, or not one JSON object. Nothing of it is readable then, its id included.</summary>
    public bool IsMalformed { get; init; }

    /// <summary>The fields the line names.</summary>
    public ProofItemSetField Seen { get; set; }

    /// <summary>The fields the line names more than once: none of them has a value.</summary>
    public ProofItemSetField Twice { get; set; }

    /// <summary>The fields whose value is of another type, or out of the field's range.</summary>
    public ProofItemSetField Invalid { get; set; }

    /// <summary>The first name of the line that is no field, as a refusal shows it; null when there is none.</summary>
    public string? Unknown { get; set; }

    /// <summary>The id, when the line gives one; null otherwise. It is the row's only when the field reads.</summary>
    public string? Id { get; set; }

    /// <summary>Where the challenge stands.</summary>
    public ProofItemSetPlace Challenge { get; set; }

    /// <summary>Where the solution stands.</summary>
    public ProofItemSetPlace Solution { get; set; }

    /// <summary>Where the entries of the namespaces stand, in their order.</summary>
    public IReadOnlyList<ProofItemSetPlace> Open { get; set; } = [];

    /// <summary>The label, as the line writes the word.</summary>
    public string Expected { get; set; } = ProofRunWords.NONE;

    /// <summary>The tags.</summary>
    public string Tags { get; set; } = "";

    #endregion
}
