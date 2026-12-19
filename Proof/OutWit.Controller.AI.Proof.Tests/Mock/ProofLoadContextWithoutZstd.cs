using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Loader;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// A load context that gives an assembly loaded into it whatever the tests' own context has, but
/// for the zstd library: asked for that, it gives an empty assembly of the library's name, which
/// holds no type. It keeps the names it was asked for.
/// <para>
/// Refusing the library by throwing is not enough: once the tests' own context has loaded it (the
/// engine's plugin loader does, reading the model's types), the runtime hands that one to a context
/// whose <see cref="Load"/> threw, and the context would not be without it.
/// </para>
/// </summary>
internal sealed class ProofLoadContextWithoutZstd : AssemblyLoadContext
{
    #region Constants

    /// <summary>The name of the zstd library's assembly.</summary>
    public const string ZSTD = "ZstdSharp";

    /// <summary>The stand-in's version: above any the model may name, so that the runtime takes it for the reference.</summary>
    private static readonly Version STAND_IN_VERSION = new(255, 0, 0, 0);

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override Assembly? Load(AssemblyName assemblyName)
    {
        Asked.Add(assemblyName.Name ?? "");
        return assemblyName.Name == ZSTD ? LoadFromStream(StandIn()) : null;
    }

    #endregion

    #region Tools

    /// <summary>The bytes of an assembly of the library's name that holds no type.</summary>
    private static MemoryStream StandIn()
    {
        var builder = new PersistedAssemblyBuilder(new AssemblyName(ZSTD) { Version = STAND_IN_VERSION }, typeof(object).Assembly);
        builder.DefineDynamicModule(ZSTD);
        var stream = new MemoryStream();
        builder.Save(stream);
        stream.Position = 0;
        return stream;
    }

    #endregion

    #region Properties

    /// <summary>The names of the assemblies the context was asked for.</summary>
    public List<string> Asked { get; } = [];

    #endregion
}
