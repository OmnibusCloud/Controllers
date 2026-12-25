using System.Collections;
using System.Reflection;
using MemoryPack;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Model;

/// <summary>
/// A server keeps for a job, and carries to and from the machines of another server, the blobs its variables
/// name (<see cref="ProofTestBlobWalk"/>), and opens none to look for more. So every blob in an object that
/// goes through a job's variables is one it finds there; and an object that names a blob and travels inside
/// another blob is on a list here, with who names its blobs beside it.
/// </summary>
[TestFixture]
public sealed class ProofBlobNamesTests
{
    #region Constants

    /// <summary>What travels between the server and a machine inside a blob and names blobs itself, and the member of the reference beside that blob which names them too.</summary>
    private static readonly IReadOnlyDictionary<Type, string> INSIDE = new Dictionary<Type, string>
    {
        [typeof(ProofConfirmEntryData)] = $"{nameof(ProofBatchData)}.{nameof(ProofBatchData.ExportBlobIds)}",
        [typeof(ProofCheckRowData)] = $"{nameof(ProofResultBatchData)}.{nameof(ProofResultBatchData.ExportBlobIds)}",
        [typeof(ProofChallengeRowData)] = $"{nameof(ProofResultBatchData)}.{nameof(ProofResultBatchData.ExportBlobIds)}"
    };

    /// <summary>The namespaces of what the server writes for itself and no machine is given: a run's ledger, and a certificate's.</summary>
    private static readonly string[] SERVERS = [typeof(ProofLedgerData).Namespace!, typeof(ProofReplayInputsData).Namespace!];

    #endregion

    #region Tests

    [TestCaseSource(nameof(Travelling))]
    public void EveryBlobOfWhatAJobsVariableHoldsIsFoundTest(Type type)
    {
        var named = new List<Guid>();
        var value = Filled(type, named);

        var arrived = MemoryPackSerializer.Deserialize(type, MemoryPackSerializer.Serialize(type, value));

        Assert.That(ProofTestBlobWalk.Find(new List<object?> { arrived }), Is.EquivalentTo(named));
    }

    [Test]
    public void WhatNamesABlobInsideABlobHasItNamedBesideItTest()
    {
        var reached = new HashSet<Type>(Travelling().SelectMany(Within));
        var unreached = new[] { typeof(ProofBatchData).Assembly, typeof(ProofExportBlobData).Assembly }
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.GetCustomAttributes(inherit: false).Any(attribute => attribute.GetType().Name == "MemoryPackableAttribute") && !typeof(IWitVariable).IsAssignableFrom(type))
            .Where(type => !SERVERS.Contains(type.Namespace) && !reached.Contains(type) && Within(type).Any(NamesABlob));

        Assert.That(unreached, Is.EquivalentTo(INSIDE.Keys), "a type that names a blob and is in no variable of a job: the reference beside the blob it travels in has to name its blobs too");
        foreach (var member in INSIDE.Values.Distinct().Select(name => name.Split('.')))
            Assert.That(typeof(ProofBatchData).Assembly.GetType($"{typeof(ProofBatchData).Namespace}.{member[0]}")!.GetProperty(member[1])!.PropertyType, Is.EqualTo(typeof(List<Guid>)));
    }

    #endregion

    #region Tools

    /// <summary>The controller's own types of what a job's variables hold: the parameters and the returned values of its activities.</summary>
    private static IEnumerable<Type> Travelling()
    {
        return typeof(ProofExportBlobData).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(IWitVariable).IsAssignableFrom(type))
            .Select(type => Element(type.GetProperty(nameof(IWitVariable.Value), BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)?.PropertyType ?? ValueOf(type)))
            .Where(IsOurs)
            .Distinct()
            .OrderBy(type => type.Name, StringComparer.Ordinal);
    }

    /// <summary>What a variable's class holds: the argument of the platform's generic class it is made of.</summary>
    private static Type ValueOf(Type variable)
    {
        for (var type = variable.BaseType; type != null; type = type.BaseType)
        {
            if (type.IsGenericType)
                return type.GetGenericArguments()[^1];
        }

        return typeof(object);
    }

    /// <summary>A type and those of its members, and of theirs, that are the controller's.</summary>
    private static IEnumerable<Type> Within(Type type)
    {
        var met = new HashSet<Type>();
        var left = new Stack<Type>([type]);
        while (left.TryPop(out var next))
        {
            if (!met.Add(next))
                continue;

            foreach (var member in Members(next).Select(property => Element(property.PropertyType)).Where(IsOurs))
                left.Push(member);
        }

        return met;
    }

    private static bool NamesABlob(Type type)
    {
        return Members(type).Any(property => Element(property.PropertyType) == typeof(Guid));
    }

    /// <summary>A value whose every blob is named, each another one, and whose every list has one element.</summary>
    private static object Filled(Type type, List<Guid> named)
    {
        var value = Activator.CreateInstance(type)!;
        foreach (var property in Members(type))
        {
            var element = Element(property.PropertyType);
            if (element != typeof(Guid) && !IsOurs(element))
                continue;

            object member;
            if (element == typeof(Guid))
            {
                named.Add(Guid.NewGuid());
                member = named[^1];
            }
            else
                member = Filled(element, named);

            if (property.PropertyType.IsGenericType && typeof(IEnumerable).IsAssignableFrom(property.PropertyType))
            {
                var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(element))!;
                list.Add(member);
                member = list;
            }

            property.SetValue(value, member);
        }

        return value;
    }

    private static IEnumerable<PropertyInfo> Members(Type type)
    {
        return type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.GetCustomAttribute<MemoryPackOrderAttribute>() != null);
    }

    /// <summary>What a member holds: the element of a list, or the member's own type, without its question mark.</summary>
    private static Type Element(Type type)
    {
        var element = type.IsGenericType && typeof(IEnumerable).IsAssignableFrom(type) ? type.GetGenericArguments()[^1] : type;
        return Nullable.GetUnderlyingType(element) ?? element;
    }

    private static bool IsOurs(Type type)
    {
        return type is { IsClass: true, IsAbstract: false } && (type.Assembly == typeof(ProofBatchData).Assembly || type.Assembly == typeof(ProofExportBlobData).Assembly);
    }

    #endregion
}
