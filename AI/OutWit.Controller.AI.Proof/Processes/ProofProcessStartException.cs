namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// A program could not be started under the controller's caps, or its process tree could not be
/// held; nothing of it runs.
/// </summary>
internal sealed class ProofProcessStartException : Exception
{
    #region Constructors

    /// <summary>
    /// Makes the exception.
    /// </summary>
    /// <param name="message">What failed.</param>
    /// <param name="inner">The error behind it, if any.</param>
    public ProofProcessStartException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }

    #endregion
}
