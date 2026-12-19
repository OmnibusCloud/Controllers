using Mono.Cecil;
using Mono.Cecil.Cil;
using OutWit.Controller.AI.Proof.Adapters;

namespace OutWit.Controller.AI.Proof.Tests.Adapters;

/// <summary>
/// What the controller's code hands a job's variables, read from its compiled form, every adapter's every call: a
/// collection is set only through the one place that copies it to a list (<see cref="ProofAdapterTools.TrySetList{T}"/>),
/// and every value set otherwise, and every item of such a list, is of a type MemoryPack has a formatter for and that is
/// the value's own type: a sealed type of the model, a text, a number or another value of the system, never an
/// interface, an abstract or open type, or an object. A server keeps a job's variables by the type each value has at run
/// time; a collection expression typed as an interface has a type the compiler makes, which MemoryPack does not know.
/// </summary>
[TestFixture]
public sealed class ProofAdapterVariableTypesTests
{
    #region Constants

    private const string SET_VALUE = "TrySetValue";
    private const string SET_COLLECTION = "TrySetCollection";
    private const string ENGINE = "OutWit.Engine.";
    private const string ADAPTER = "WitActivityAdapterProof";
    private const string MEMORY_PACKABLE = "MemoryPack.MemoryPackableAttribute";

    private static readonly IReadOnlyList<string> DIRECT = ["SetValue", "SetCollection"];
    private static readonly IReadOnlyList<string> KEPT_GENERICS = ["System.Collections.Generic.List`1", "System.Nullable`1"];

    #endregion

    #region Fields

    private DefaultAssemblyResolver m_resolver = null!;
    private AssemblyDefinition m_controller = null!;
    private List<(MethodDefinition Caller, MethodReference Called)> m_calls = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        var location = typeof(ProofAdapterTools).Assembly.Location;
        m_resolver = new DefaultAssemblyResolver();
        m_resolver.AddSearchDirectory(Path.GetDirectoryName(location)!);
        m_resolver.AddSearchDirectory(Path.GetDirectoryName(typeof(object).Assembly.Location)!);
        m_controller = AssemblyDefinition.ReadAssembly(location, new ReaderParameters { AssemblyResolver = m_resolver });
        m_calls =
        [
            .. m_controller.MainModule.GetTypes().SelectMany(type => type.Methods).Where(method => method.HasBody)
                .SelectMany(method => method.Body.Instructions.Where(instruction => instruction.OpCode == OpCodes.Call || instruction.OpCode == OpCodes.Callvirt)
                    .Select(instruction => (method, (MethodReference)instruction.Operand)))
        ];
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        m_controller.Dispose();
        m_resolver.Dispose();
    }

    #endregion

    #region Tests

    [Test]
    public void EveryCollectionIsSetThroughTheOnePlaceThatCopiesItTest()
    {
        var collections = SetsOf(SET_COLLECTION);
        var lists = SetsOf(nameof(ProofAdapterTools.TrySetList));

        Assert.Multiple(() =>
        {
            Assert.That(collections.Select(call => Name(call.Caller)), Is.EqualTo(new[] { typeof(ProofAdapterTools).FullName + "::" + nameof(ProofAdapterTools.TrySetList) }),
                "the pool's collection is set in one place, which copies what it is given to a list");
            Assert.That(lists, Has.Count.GreaterThanOrEqualTo(4), "the walk finds the adapters that set a collection");
            Assert.That(m_calls.Where(call => call.Called.DeclaringType.FullName.StartsWith(ENGINE, StringComparison.Ordinal) && DIRECT.Contains(call.Called.Name)).Select(call => Name(call.Caller)),
                Is.Empty, "no variable is set but through the pool");
        });
    }

    [Test]
    public void EveryValueAVariableIsGivenIsOfATypeTheServerKeepsTest()
    {
        var calls = SetsOf(SET_VALUE).Concat(SetsOf(nameof(ProofAdapterTools.TrySetList))).ToList();

        var unkept = calls.Select(call => (Call: call, Type: ((GenericInstanceMethod)call.Called).GenericArguments[0]))
            .Select(set => (set.Call, set.Type, Why: Unkept(set.Type)))
            .Where(set => set.Why != null)
            .Select(set => $"{Name(set.Call.Caller)}: {set.Call.Called.Name}<{set.Type.FullName}>: {set.Why}");

        Assert.Multiple(() =>
        {
            Assert.That(calls.Select(call => call.Called), Has.All.InstanceOf<GenericInstanceMethod>());
            Assert.That(unkept, Is.Empty);
        });
    }

    [Test]
    public void EveryAdapterSetsItsVariableInAPlaceTheWalkHoldsTest()
    {
        var setting = SetsOf(SET_VALUE).Concat(SetsOf(nameof(ProofAdapterTools.TrySetList))).Select(call => Outermost(call.Caller.DeclaringType)).ToHashSet();
        var adapters = m_controller.MainModule.Types.Where(type => type.Name.StartsWith(ADAPTER, StringComparison.Ordinal) && !type.IsAbstract).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(adapters, Has.Count.GreaterThanOrEqualTo(20), "the walk finds the adapters");
            Assert.That(adapters.Where(adapter => !Chain(adapter).Any(setting.Contains)).Select(adapter => adapter.Name), Is.Empty,
                "every adapter, or a base of it, sets the value it returns");
        });
    }

    #endregion

    #region Tools

    /// <summary>The calls of a method of that name of the engine's, or of the one place's.</summary>
    private List<(MethodDefinition Caller, MethodReference Called)> SetsOf(string name)
    {
        return
        [
            .. m_calls.Where(call => call.Called.Name == name
                                     && (call.Called.DeclaringType.FullName.StartsWith(ENGINE, StringComparison.Ordinal) || call.Called.DeclaringType.FullName == typeof(ProofAdapterTools).FullName))
        ];
    }

    /// <summary>
    /// Why a server could not keep a value whose type the code says this is, by that type alone; null when it can. A type
    /// parameter is each type an adapter of the controller closes it with.
    /// </summary>
    private string? Unkept(TypeReference type)
    {
        switch (type)
        {
            case GenericParameter parameter:
                return Closings(parameter) is { Count: > 0 } closings ? closings.Select(Unkept).FirstOrDefault(why => why != null) : "a type parameter no adapter closes";
            case ArrayType array:
                return array.IsVector ? Unkept(array.ElementType) : "an array of more than one rank";
            case GenericInstanceType generic when KEPT_GENERICS.Contains(generic.ElementType.FullName):
                return Unkept(generic.GenericArguments[0]);
            case GenericInstanceType generic:
                return generic.Resolve() is { IsInterface: true } ? "an interface: the value's own type is another one" : "a generic type other than a list";
        }

        if (type.IsPrimitive || type.FullName == typeof(string).FullName || (type.IsValueType && type.Namespace == nameof(System)))
            return null;

        var definition = type.Resolve();
        if (definition == null)
            return "a type that cannot be resolved";

        if (definition.IsInterface || definition.IsAbstract || definition.FullName == typeof(object).FullName)
            return "an interface, an abstract type or an object: the value's own type is another one";

        if (!definition.IsSealed)
            return "not sealed: a value may be of a type made from it";

        return definition.CustomAttributes.Any(attribute => attribute.AttributeType.FullName == MEMORY_PACKABLE) ? null : "a type MemoryPack has no formatter for";
    }

    /// <summary>
    /// The types the controller's types close a type parameter of a type with, each base one step at a time. The code of
    /// an async method or a lambda lies in a type the compiler nests in the type it is written in, whose first type
    /// parameters are that type's own, in their order; the method's own type parameters come after them and are closed
    /// by no type.
    /// </summary>
    private List<TypeReference> Closings(GenericParameter parameter)
    {
        if (parameter.Owner is not TypeReference owner || owner.Resolve() is not { } nested)
            return [];

        var definition = Outermost(nested);
        if (parameter.Position >= definition.GenericParameters.Count)
            return [];

        return
        [
            .. m_controller.MainModule.GetTypes().Select(type => type.BaseType).OfType<GenericInstanceType>()
                .Where(generic => generic.ElementType.Resolve() == definition)
                .Select(generic => generic.GenericArguments[parameter.Position])
        ];
    }

    /// <summary>A type and its bases within the controller.</summary>
    private static IEnumerable<TypeDefinition> Chain(TypeDefinition type)
    {
        for (var at = type; at != null; at = at.BaseType?.Resolve())
            yield return at;
    }

    /// <summary>The type a method's code is of: a lambda's or an async method's type is the type it is written in.</summary>
    private static TypeDefinition Outermost(TypeDefinition type)
    {
        while (type.DeclaringType != null)
            type = type.DeclaringType;

        return type;
    }

    private static string Name(MethodDefinition method)
    {
        return Outermost(method.DeclaringType).FullName + "::" + method.Name;
    }

    #endregion
}
