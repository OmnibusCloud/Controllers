using MemoryPack;
using OutWit.Engine.Data.Serialization;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// A job's variables as a server keeps them when the job ends: each value is written with MemoryPack by the type it has
/// at run time, once the engine's own formatters are registered (<see cref="SerializationCore"/>), under a key made of
/// that type's full name and its assembly's name; it is read back by the type the key names. These are the steps of
/// WitCloud's job store, whose converter is internal to the server: the engine's registration and MemoryPack are the
/// very ones the server calls, and the key is made and resolved as the server makes and resolves it. A value whose type
/// MemoryPack has no formatter for cannot be written, and the server cannot save the job.
/// </summary>
internal static class VisionJobSnapshot
{
    #region Constants

    private const char KEY_SEPARATOR = '|';

    #endregion

    #region Functions

    /// <summary>Holds every variable of a job to being kept by a server as it is.</summary>
    /// <param name="variables">The job's variables.</param>
    public static void AssertKept(IEnumerable<IWitVariable> variables)
    {
        Assert.That(Unkept(variables), Is.Empty, "every variable of the job is kept by a server by the type its value has");
    }

    /// <summary>The variables a server could not keep as they are: a line each, with its name, its value's type and why.</summary>
    /// <param name="variables">The job's variables.</param>
    /// <returns>The lines; none when the server keeps them all.</returns>
    public static IReadOnlyList<string> Unkept(IEnumerable<IWitVariable> variables)
    {
        var unkept = new List<string>();
        foreach (var variable in variables)
        {
            var value = variable.Value;
            if (Unkept(value) is { } why)
                unkept.Add($"{variable.Name}: {value!.GetType()}: {why}");
        }

        return unkept;
    }

    /// <summary>Why a server could not keep a value as it is.</summary>
    /// <param name="value">The value; null is kept as no value.</param>
    /// <returns>The reason; null when the server writes it and reads the same value back.</returns>
    public static string? Unkept(object? value)
    {
        if (value == null)
            return null;

        SerializationCore.EnsureRegistered();
        var type = value.GetType();
        if (Key(type) is not { } key)
            return "the type has no full name or no assembly name";

        byte[] bytes;
        try
        {
            bytes = MemoryPackSerializer.Serialize(type, value);
        }
        catch (Exception exception)
        {
            return "not written: " + exception.Message;
        }

        var resolved = Resolve(key);
        if (resolved != type)
            return $"its key names {resolved?.ToString() ?? "no type"}";

        object? back;
        try
        {
            back = MemoryPackSerializer.Deserialize(resolved, bytes);
        }
        catch (Exception exception)
        {
            return "not read: " + exception.Message;
        }

        if (back == null || back.GetType() != type)
            return $"read back as {back?.GetType().ToString() ?? "nothing"}";

        return MemoryPackSerializer.Serialize(type, back).AsSpan().SequenceEqual(bytes) ? null : "read back as another value";
    }

    #endregion

    #region Tools

    /// <summary>The key a server keeps a value's type by: its full name and its assembly's name.</summary>
    private static string? Key(Type type)
    {
        var assembly = type.Assembly.GetName().Name;
        return type.FullName is { } name && !string.IsNullOrWhiteSpace(assembly) ? name + KEY_SEPARATOR + assembly : null;
    }

    /// <summary>The type a key names, found as a server finds it: by the name and the assembly, then among the loaded assemblies.</summary>
    private static Type? Resolve(string key)
    {
        var at = key.LastIndexOf(KEY_SEPARATOR);
        var (name, assembly) = (key[..at], key[(at + 1)..]);

        return Type.GetType($"{name}, {assembly}", throwOnError: false)
               ?? Type.GetType(name, throwOnError: false)
               ?? AppDomain.CurrentDomain.GetAssemblies().Where(loaded => loaded.GetName().Name == assembly)
                   .Select(loaded => loaded.GetType(name, throwOnError: false)).FirstOrDefault(found => found != null);
    }

    #endregion
}
