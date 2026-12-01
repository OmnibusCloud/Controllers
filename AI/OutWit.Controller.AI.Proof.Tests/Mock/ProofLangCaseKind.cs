namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>What a text of the corpus is handed to the sanitizer as.</summary>
internal enum ProofLangCaseKind
{
    /// <summary>The challenge of a <c>check</c> item.</summary>
    Challenge,

    /// <summary>The solution of a <c>check</c> item, for the tests' challenge.</summary>
    Solution,

    /// <summary>A module of a <c>replay</c> challenge that may import the tests' modules.</summary>
    Module
}
