using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// A node fault of <c>Render.FrameBatch.Annotated</c> on its way to the result: <see cref="Fault"/> is one
/// of <see cref="RenderAnnotatedFault"/>'s words. Its message is the word alone: nothing of a path or of
/// the file goes with it.
/// </summary>
internal sealed class RenderAnnotatedFaultException : Exception
{
    #region Constructors

    /// <summary>
    /// A fault.
    /// </summary>
    /// <param name="fault">One of <see cref="RenderAnnotatedFault"/>'s words.</param>
    public RenderAnnotatedFaultException(string fault)
        : base(fault)
    {
        Fault = fault;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The fault's word.
    /// </summary>
    public string Fault { get; }

    #endregion
}
