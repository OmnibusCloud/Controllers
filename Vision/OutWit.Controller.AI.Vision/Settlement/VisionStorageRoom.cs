using System.Reflection;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// How much one job may store on the server, as the server's blob service says it: a public
/// <c>Task&lt;long&gt; GetJobStorageHeadroomBytesAsync()</c>, which the engine's interface does not carry and which is
/// therefore read by reflection, as Corpus reads it. A server without it, one that states no number and one that
/// cannot answer say nothing, and nothing is refused for it.
/// </summary>
internal static class VisionStorageRoom
{
    #region Constants

    /// <summary>The method of the server's blob service.</summary>
    public const string METHOD = "GetJobStorageHeadroomBytesAsync";

    #endregion

    #region Functions

    /// <summary>The room one job has.</summary>
    /// <param name="blobs">The host's blob service.</param>
    /// <returns>The bytes; 0 when the server does not say.</returns>
    public static async Task<long> OfAsync(IWitBlobService blobs)
    {
        try
        {
            var method = blobs.GetType().GetMethod(METHOD, BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes);
            return method?.ReturnType == typeof(Task<long>) && method.Invoke(blobs, null) is Task<long> answer ? Math.Max(0, await answer) : 0;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return 0;
        }
    }

    #endregion
}
