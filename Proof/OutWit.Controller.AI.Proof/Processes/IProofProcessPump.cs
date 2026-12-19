namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// What reads a program's standard output to its end while the program runs, so that the pipe
/// never fills: line by line into a sink (<see cref="ProofProcessLines"/>), or byte for byte into
/// a file (<see cref="ProofProcessFile"/>).
/// </summary>
internal interface IProofProcessPump
{
    #region Functions

    /// <summary>Reads the stream to its end. An error of the stream ends the reading as its end does.</summary>
    /// <param name="stream">The stream.</param>
    void Pump(Stream stream);

    #endregion

    #region Properties

    /// <summary>The bytes taken.</summary>
    long Bytes { get; }

    /// <summary>The bytes past the pump's bound, drained and not taken.</summary>
    long Dropped { get; }

    #endregion
}
