using Mono.Cecil;

namespace OutWit.Controller.AI.Proof.Tests.Loading;

/// <summary>
/// The engine's interfaces as the next version of them is for the controller: the assembly the tests run
/// with, its version raised and the cache storage in it, which is the one thing the controller looks for
/// there. The interface is given the name, the method and the shape the engine's own has.
/// </summary>
internal static class ProofEngineInterfaces
{
    #region Constants

    /// <summary>The assembly's file.</summary>
    public const string FILE = "OutWit.Engine.Interfaces.dll";

    /// <summary>The version the written assembly has.</summary>
    public const string VERSION = "1.1.7.0";

    private const string NAMESPACE = "OutWit.Engine.Interfaces";
    private const string NAME = "IWitCacheStorage";
    private const string METHOD = "GetFolder";
    private const string PARAMETER = "controllerName";

    #endregion

    #region Functions

    /// <summary>
    /// Writes the assembly with the cache storage.
    /// </summary>
    /// <param name="source">The assembly without it.</param>
    /// <param name="target">The file that is written.</param>
    public static void WithCacheStorage(string source, string target)
    {
        using var assembly = AssemblyDefinition.ReadAssembly(source);
        var module = assembly.MainModule;
        Assert.That(module.GetType(NAMESPACE, NAME), Is.Null, "the version the tests run with has no cache storage yet");

        var type = new TypeDefinition(NAMESPACE, NAME, TypeAttributes.Public | TypeAttributes.Interface | TypeAttributes.Abstract);
        var method = new MethodDefinition(METHOD, MethodAttributes.Public | MethodAttributes.Abstract | MethodAttributes.Virtual | MethodAttributes.HideBySig | MethodAttributes.NewSlot, module.TypeSystem.String);
        method.Parameters.Add(new ParameterDefinition(PARAMETER, ParameterAttributes.None, module.TypeSystem.String));
        type.Methods.Add(method);
        module.Types.Add(type);

        assembly.Name.Version = new Version(VERSION);
        assembly.Write(target);
    }

    #endregion
}
