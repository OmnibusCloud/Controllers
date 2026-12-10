namespace OutWit.Controller.AI.Vision.Spike.Hostile;

/// <summary>
/// A file R-4's checks refuse before the reader sees it; <see cref="Word"/> says which check.
/// </summary>
internal sealed class ExrPreflightException : Exception
{
    #region Constructors

    public ExrPreflightException(string word, string detail)
        : base($"{word}: {detail}")
    {
        Word = word;
    }

    #endregion

    #region Properties

    public string Word { get; }

    #endregion
}
