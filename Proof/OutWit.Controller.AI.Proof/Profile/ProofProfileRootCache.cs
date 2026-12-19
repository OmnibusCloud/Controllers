using System.Reflection;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The store in the host's cache storage: the folder a host keeps for the controller between its runs,
/// so a node fetches and unpacks a profile once and not once for each life of the client.
/// <para>
/// The interface (<see cref="INTERFACE"/>) came to the engine's package after this controller's own, so
/// it is looked up by its name in the host's copy of that package: on a host that does not know it the
/// controller loads as on any other, and takes the temp storage (<see cref="ProofProfileRootTemp"/>). What
/// the interface asks of a controller holds for the store: it is a cache, the machine's user may clear
/// it, and everything in it is checked when it is used and made again when it is gone.
/// </para>
/// </summary>
internal sealed class ProofProfileRootCache : IProofProfileRoot
{
    #region Constants

    /// <summary>The interface, by its full name.</summary>
    public const string INTERFACE = "OutWit.Engine.Interfaces.IWitCacheStorage";

    private const string METHOD = "GetFolder";

    #endregion

    #region Constructors

    private ProofProfileRootCache(string folder)
    {
        Folder = folder;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Asks a host for the controller's cache folder.
    /// </summary>
    /// <param name="services">The host's services.</param>
    /// <param name="problem">Why a host that has a cache storage gave no folder, in words without a path; empty when it has none or gave one.</param>
    /// <param name="type">The interface; null: the host's own, when its engine knows it.</param>
    /// <returns>The root; null when the host has no cache storage, or it gave no folder.</returns>
    public static ProofProfileRootCache? Of(IServiceProvider services, out string problem, Type? type = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        problem = "";
        type ??= typeof(IWitTempStorage).Assembly.GetType(INTERFACE);
        if (type == null || services.GetService(type) is not { } storage || type.GetMethod(METHOD, [typeof(string)]) is not { } method)
            return null;

        try
        {
            if (method.Invoke(storage, [ControllerBuildInfo.NAME]) is string { Length: > 0 } folder && Path.IsPathFullyQualified(folder))
                return new ProofProfileRootCache(Path.GetFullPath(folder));

            problem = "it gave no absolute folder";
        }
        catch (TargetInvocationException exception)
        {
            // The message of an error of files can name the folder.
            problem = (exception.InnerException ?? exception).GetType().Name;
        }

        return null;
    }

    #endregion

    #region IProofProfileRoot

    /// <inheritdoc />
    public string Folder { get; }

    #endregion
}
