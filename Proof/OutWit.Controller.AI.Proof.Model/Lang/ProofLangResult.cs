using System.Diagnostics.CodeAnalysis;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// What the check of a Lean text gives: the text as accepted, with the facts a caller needs, or
/// the one refusal. Never both, never neither.
/// </summary>
/// <typeparam name="T">What an accepted text of this kind is.</typeparam>
public sealed class ProofLangResult<T> where T : class
{
    #region Constructors

    internal ProofLangResult(T value)
    {
        Value = value;
    }

    internal ProofLangResult(ProofRefusalData refusal)
    {
        Refusal = refusal;
    }

    #endregion

    #region Properties

    /// <summary>The accepted text; null when the text was refused.</summary>
    public T? Value { get; }

    /// <summary>The refusal; null when the text was accepted.</summary>
    public ProofRefusalData? Refusal { get; }

    /// <summary>Whether the text was accepted.</summary>
    [MemberNotNullWhen(true, nameof(Value))]
    [MemberNotNullWhen(false, nameof(Refusal))]
    public bool IsAccepted => Value != null;

    #endregion
}
