namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// The class of an item's first error (the <c>error_kind</c> of a row), told by the opening words
/// of Lean's message (<see cref="ProofCheckErrorKinds"/>).
/// </summary>
internal enum ProofCheckErrorKind
{
    /// <summary>The item has no error.</summary>
    None,

    /// <summary>A name Lean does not know.</summary>
    UnknownIdentifier,

    /// <summary>A term of another type than the one expected.</summary>
    TypeMismatch,

    /// <summary>A proof that left goals open.</summary>
    UnsolvedGoals,

    /// <summary>A tactic that failed.</summary>
    TacticFailed,

    /// <summary>Text Lean's parser could not read.</summary>
    Syntax,

    /// <summary>Any other message.</summary>
    Other
}
