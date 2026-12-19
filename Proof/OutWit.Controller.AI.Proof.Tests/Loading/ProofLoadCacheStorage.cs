using System.Collections.Concurrent;
using System.Reflection;

namespace OutWit.Controller.AI.Proof.Tests.Loading;

/// <summary>
/// A host's cache storage whose interface the tests are not built against: an object of whatever the
/// host's engine calls so, made when the process runs. It gives a controller a folder of its own and keeps
/// the names it was asked for.
/// </summary>
public class ProofLoadCacheStorage : DispatchProxy
{
    #region Functions

    /// <summary>Makes a cache storage.</summary>
    /// <param name="type">The interface.</param>
    /// <param name="root">The folder the controllers' lie in.</param>
    /// <returns>An object of the interface.</returns>
    public static object Of(Type type, string root)
    {
        var storage = Create(type, typeof(ProofLoadCacheStorage));
        ((ProofLoadCacheStorage)storage).Root = root;
        return storage;
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        var name = (string)args!.Single()!;
        Asked.Enqueue(name);
        return Directory.CreateDirectory(Path.Combine(Root, name)).FullName;
    }

    #endregion

    #region Properties

    /// <summary>The names the folders were asked for by.</summary>
    public static ConcurrentQueue<string> Asked { get; } = new();

    private string Root { get; set; } = "";

    #endregion
}
