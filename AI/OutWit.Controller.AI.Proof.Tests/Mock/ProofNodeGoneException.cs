namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// What the server meets when a machine has left. It says nothing of where it was thrown: that is a line of this
/// project, whose folder is in the server's log then, and on a build machine below the user's own.
/// </summary>
internal sealed class ProofNodeGoneException : IOException
{
    #region Constructors

    /// <summary>Makes it.</summary>
    public ProofNodeGoneException()
        : base("the connection to the node was closed")
    {
    }

    #endregion

    #region Properties

    /// <summary>None.</summary>
    public override string? StackTrace => null;

    #endregion
}
