namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// The part of an assembled text a message of Lean's stands in, by its line.
/// </summary>
internal enum ProofCheckPart
{
    /// <summary>The lines that import the profile's modules and the controller's own.</summary>
    Imports,

    /// <summary>The rest of the header: the budget, the namespaces the profile and the item open.</summary>
    Item,

    /// <summary>The challenge, with the lines of the controller's own around it (its namespace, its measuring command).</summary>
    Challenge,

    /// <summary>The solution, with its measuring command and, for a proof body, the challenge's head written before it.</summary>
    Solution,

    /// <summary>The line of the report command.</summary>
    Report,

    /// <summary>A line outside the text.</summary>
    Outside
}
