namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// A document cannot be written from what it was given: a ledger or rows that are not the contract's.
/// Nothing is written then.
/// </summary>
public sealed class VisionDocumentException : Exception
{
    #region Constructors

    /// <summary>
    /// Makes the exception.
    /// </summary>
    /// <param name="message">What is not the contract's, in a fixed sentence.</param>
    public VisionDocumentException(string message)
        : base(message)
    {
    }

    #endregion
}
