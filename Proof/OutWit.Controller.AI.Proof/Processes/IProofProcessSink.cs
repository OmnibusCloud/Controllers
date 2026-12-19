namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// What takes the lines of a program's standard output as they come, one at a time, on one
/// thread.
/// </summary>
internal interface IProofProcessSink
{
    #region Functions

    /// <summary>A line, without its line end, decoded as UTF-8.</summary>
    /// <param name="line">The line.</param>
    void Line(string line);

    /// <summary>A line longer than the line cap: it was not read.</summary>
    /// <param name="length">Its length in bytes.</param>
    void Overlong(long length);

    #endregion
}
