namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// What stands at the top of the text an item becomes, before anything of the item: the
/// modules of the profile, the namespaces the profile opens for every item, and the item's
/// budget. All of it is the controller's own data, not a stranger's: it is written into the text
/// as it is, after a check that each name is a name.
/// </summary>
public sealed class ProofLangHeader
{
    #region Constants

    /// <summary>
    /// The budget a challenge is held to, as the value of Lean's option <c>maxHeartbeats</c>:
    /// Lean's own default, 200,000. It is the profile's, never an item's: a challenge that does
    /// not elaborate within it does not elaborate on the profile (<c>challenge_error</c>), and one
    /// that does is not made a <c>challenge_error</c> by an item's lower budget. The assembler
    /// sets it for the challenge's command alone; the solution keeps the item's budget.
    /// </summary>
    public const long CHALLENGE_MAX_HEARTBEATS = 200_000;

    #endregion

    #region Properties

    /// <summary>The modules the profile imports, in order (for example <c>Mathlib</c>).</summary>
    public IReadOnlyList<string> Imports { get; init; } = [];

    /// <summary>The namespaces the profile opens for every item, in order; none: no such line is written.</summary>
    public IReadOnlyList<string> Open { get; init; } = [];

    /// <summary>
    /// The budget of the item, as the value of Lean's option <c>maxHeartbeats</c>: at least 1.
    /// It stands before anything of the item and holds the solution; the challenge is held to
    /// <see cref="CHALLENGE_MAX_HEARTBEATS"/> instead. An item may not set the option itself.
    /// </summary>
    public long MaxHeartbeats { get; init; }

    #endregion
}
