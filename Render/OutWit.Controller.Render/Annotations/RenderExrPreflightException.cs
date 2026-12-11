namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// An EXR <see cref="RenderExrPreflight"/> refuses before the reader sees it; <see cref="Word"/> says which
/// check (<c>file_size</c>, <c>magic</c>, <c>version</c>, <c>header</c>, <c>parts</c>, <c>channels</c>,
/// <c>compression</c>, <c>window</c>, <c>chunk_count</c>, <c>offsets</c>, <c>chunk</c>, <c>pixels</c>).
/// The message adds a detail of the file, never a path.
/// </summary>
internal sealed class RenderExrPreflightException : Exception
{
    #region Constants

    /// <summary>
    /// The word of a data or display window that is not the task's resolution.
    /// </summary>
    public const string WINDOW = "window";

    #endregion

    #region Constructors

    /// <summary>
    /// A refusal.
    /// </summary>
    /// <param name="word">The check that refused the file.</param>
    /// <param name="detail">What it found.</param>
    public RenderExrPreflightException(string word, string detail)
        : base($"{word}: {detail}")
    {
        Word = word;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The check that refused the file.
    /// </summary>
    public string Word { get; }

    #endregion
}
