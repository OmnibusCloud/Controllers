using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using OutWit.Common.MemoryPack;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Data.Conditions;
using OutWit.Engine.Data.References;
using OutWit.Engine.Data.Serialization;
using OutWit.Engine.Data.Variables;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Testing;

/// <summary>
/// What a controller's types are on the wire and in a script: the name a script gives each of them,
/// the members each has in order, and the very bytes one sample of each makes. Most of these types
/// write no order down, so their layout is the order of their declarations: a member moved in the
/// source is a wire break that compiles and passes every clone test. Here it changes the bytes. Where
/// a type numbers its members, the numbers are the order.
///
/// Every reference in a sample is named after its member, so the bytes tell the members apart.
/// </summary>
internal sealed class WireLayout
{
    #region Constants

    private const string MEMORY_PACKABLE = "MemoryPackableAttribute";

    private const string MEMORY_PACK_IGNORE = "MemoryPackIgnoreAttribute";

    private const string MEMORY_PACK_ORDER = "MemoryPackOrderAttribute";

    private const string COMMENT = "What the controller's types are in a script and on the wire. 'names': the name a script uses, and its type. 'types': for every type that travels, its members in wire order and the bytes of one sample. Fleets and stored scripts are built against this. A name is never changed. A member is only ever appended, at the end: then the bytes here change, and the bytes that stood here before must still be read. Nothing else may change this file.";

    #endregion

    #region Fields

    private readonly IReadOnlyDictionary<Type, object> m_models;

    private readonly IReadOnlyList<Assembly> m_assemblies;

    private readonly Func<Type, bool> m_isOwn;

    #endregion

    #region Constructors

    /// <summary>
    /// The layout of a controller.
    /// </summary>
    /// <param name="assemblies">The controller's assembly and its Model's.</param>
    /// <param name="models">A sample of every type that is neither an activity nor a variable, and a value for every variable, by type.</param>
    /// <param name="isOwn">Which types of the assemblies are this controller's, when it shares one of them with another controller; null for all.</param>
    public WireLayout(IReadOnlyList<Assembly> assemblies, IReadOnlyDictionary<Type, object> models, Func<Type, bool>? isOwn = null)
    {
        SerializationCore.EnsureRegistered();

        m_assemblies = assemblies;
        m_models = models;
        m_isOwn = isOwn ?? (_ => true);
    }

    #endregion

    #region Functions

    /// <summary>The types that travel, by name.</summary>
    /// <returns>Every MemoryPack type of the assemblies; a generic one as it is used, with <see cref="double"/>.</returns>
    public IReadOnlyList<Type> Types()
    {
        return m_assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .Where(m_isOwn)
            .Where(type => type.GetCustomAttributes(inherit: false).Any(attribute => attribute.GetType().Name == MEMORY_PACKABLE))
            .Select(type => type.IsGenericTypeDefinition ? type.MakeGenericType(typeof(double)) : type)
            .OrderBy(NameOf, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The names scripts use: of the activities and of the variables.</summary>
    /// <returns>The type behind each name.</returns>
    public IReadOnlyDictionary<string, string> Names()
    {
        var names = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (var type in m_assemblies.SelectMany(assembly => assembly.GetTypes()).Where(m_isOwn))
        {
            if (type.GetCustomAttribute<OperatorAttribute>(inherit: false) is { } attribute)
                names.Add($"{(typeof(IWitActivity).IsAssignableFrom(type) ? "activity" : "variable")} {attribute.Type}", type.FullName!);
        }

        return names;
    }

    /// <summary>The members of a type in wire order.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The name and the type of each.</returns>
    public static IReadOnlyList<string> Members(Type type)
    {
        return Properties(type).Select(property => $"{property.Name}: {NameOf(property.PropertyType)}").ToList();
    }

    /// <summary>The bytes of the sample of a type, the way it travels: with its name in front.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The bytes in hex.</returns>
    public string Bytes(Type type)
    {
        return Convert.ToHexString(Sample(type).ToMemoryPackBytes<object>());
    }

    /// <summary>Reads a sample back from its bytes.</summary>
    /// <param name="bytes">The bytes in hex.</param>
    /// <returns>What was read.</returns>
    public static object? Read(string bytes)
    {
        return Convert.FromHexString(bytes).FromMemoryPackBytes<object>();
    }

    /// <summary>The sample of a type: every member set, every reference named after its member.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The sample.</returns>
    public object Sample(Type type)
    {
        if (typeof(IWitActivity).IsAssignableFrom(type))
            return SampleActivity(type);

        if (typeof(IWitVariable).IsAssignableFrom(type))
            return SampleVariable(type);

        return Model(type);
    }

    /// <summary>The layout as the baseline file writes it.</summary>
    /// <returns>Indented JSON.</returns>
    public string Describe()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            writer.WriteString("comment", COMMENT);

            writer.WriteStartObject("names");
            foreach (var (name, type) in Names())
                writer.WriteString(name, type);
            writer.WriteEndObject();

            writer.WriteStartObject("types");
            foreach (var type in Types())
            {
                writer.WriteStartObject(NameOf(type));
                writer.WriteStartArray("members");
                foreach (string member in Members(type))
                    writer.WriteStringValue(member);
                writer.WriteEndArray();
                writer.WriteString("bytes", Bytes(type));
                writer.WriteEndObject();
            }
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>The name of a type as the baseline writes it.</summary>
    /// <param name="type">The type.</param>
    /// <returns>For example <c>IReadOnlyList&lt;Int32&gt;</c>.</returns>
    public static string NameOf(Type type)
    {
        if (type.IsArray)
            return $"{NameOf(type.GetElementType()!)}[]";

        if (Nullable.GetUnderlyingType(type) is { } value)
            return $"{NameOf(value)}?";

        return type.IsGenericType
            ? $"{type.Name[..type.Name.IndexOf('`')]}<{string.Join(", ", type.GetGenericArguments().Select(NameOf))}>"
            : type.Name;
    }

    #endregion

    #region Tools

    private object SampleActivity(Type type)
    {
        object activity = Activator.CreateInstance(type) ?? throw new InvalidOperationException($"{type.Name} has no parameterless constructor.");

        foreach (var property in Properties(type).Where(property => property.DeclaringType == type))
            property.SetValue(activity, Parameter(property));

        if (activity is IWitFunction function)
            function.SetReturnReference("ReturnReference");

        if (activity is IWitTransform transform)
            transform.SetTransformer(new WitActivitySpecialInvoke());

        if (activity is IWitJobBase composite)
        {
            composite.AddVariable(new WitVariableObject("Variable"));
            composite.AddActivity(new WitActivitySpecialInvoke());
        }

        return activity;
    }

    private static object Parameter(PropertyInfo property)
    {
        if (property.PropertyType == typeof(IWitCondition))
            return (WitCondition)"==";

        if (property.PropertyType == typeof(IWitParameter[]))
            return new IWitParameter[] { (WitReference)$"{property.Name}0", (WitReference)$"{property.Name}1" };

        if (property.PropertyType.IsAssignableFrom(typeof(WitReference)))
            return (WitReference)property.Name;

        throw new NotSupportedException($"{property.DeclaringType!.Name}.{property.Name} is a {NameOf(property.PropertyType)}: say here what a sample of it is.");
    }

    private object SampleVariable(Type type)
    {
        ConstructorInfo constructor = type.GetConstructors().Single(candidate => candidate.GetParameters().Length == 2);
        Type value = constructor.GetParameters()[1].ParameterType;

        return constructor.Invoke(["Name", Model(Nullable.GetUnderlyingType(value) ?? value)]);
    }

    private object Model(Type type)
    {
        if (m_models.TryGetValue(type, out object? sample))
            return sample;

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
        {
            Type element = type.GetGenericArguments()[0];
            Array list = Array.CreateInstance(element, 1);
            list.SetValue(Model(Nullable.GetUnderlyingType(element) ?? element), 0);
            return list;
        }

        throw new NotSupportedException($"The test has no sample of {NameOf(type)}.");
    }

    private static IEnumerable<PropertyInfo> Properties(Type type)
    {
        var chain = new Stack<Type>();
        for (Type? level = type; level != null && level != typeof(object); level = level.BaseType)
            chain.Push(level);

        return chain
            .SelectMany(level => level
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .OrderBy(OrderOf)
                .ThenBy(property => property.MetadataToken))
            .Where(property => property.GetIndexParameters().Length == 0)
            .Where(property => property.GetCustomAttributes(inherit: false).All(attribute => attribute.GetType().Name != MEMORY_PACK_IGNORE));
    }

    private static int OrderOf(PropertyInfo property)
    {
        CustomAttributeData? order = property.GetCustomAttributesData().FirstOrDefault(attribute => attribute.AttributeType.Name == MEMORY_PACK_ORDER);

        return order?.ConstructorArguments[0].Value is int number ? number : 0;
    }

    #endregion
}
