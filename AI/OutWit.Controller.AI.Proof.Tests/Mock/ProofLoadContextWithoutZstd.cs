using System.Reflection;
using System.Runtime.Loader;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// A load context that gives an assembly loaded into it whatever the tests' own context has, but
/// for the zstd library: asked for that, it has none. It keeps the names it was asked for.
/// </summary>
internal sealed class ProofLoadContextWithoutZstd : AssemblyLoadContext
{
    #region Constants

    /// <summary>The name of the zstd library's assembly.</summary>
    public const string ZSTD = "ZstdSharp";

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override Assembly? Load(AssemblyName assemblyName)
    {
        Asked.Add(assemblyName.Name ?? "");
        if (assemblyName.Name == ZSTD)
            throw new FileNotFoundException($"this context has no {ZSTD}");

        return null;
    }

    #endregion

    #region Properties

    /// <summary>The names of the assemblies the context was asked for.</summary>
    public List<string> Asked { get; } = [];

    #endregion
}
