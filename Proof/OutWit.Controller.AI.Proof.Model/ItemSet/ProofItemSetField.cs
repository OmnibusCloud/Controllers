namespace OutWit.Controller.AI.Proof.Model.ItemSet;

/// <summary>
/// The fields of an item, in the order the contract lists them: of two fields with the same fault the
/// earlier one here is the one a refusal names.
/// </summary>
[Flags]
internal enum ProofItemSetField
{
    /// <summary>No field.</summary>
    None = 0,

    /// <summary><c>id</c>.</summary>
    Id = 1,

    /// <summary><c>challenge</c>.</summary>
    Challenge = 2,

    /// <summary><c>solution</c>.</summary>
    Solution = 4,

    /// <summary><c>open</c>.</summary>
    Open = 8,

    /// <summary><c>expected</c>.</summary>
    Expected = 16,

    /// <summary><c>tags</c>.</summary>
    Tags = 32
}
