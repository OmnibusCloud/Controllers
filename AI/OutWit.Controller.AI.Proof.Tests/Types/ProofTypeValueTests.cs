using System.Collections;
using System.Reflection;
using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Tests.Types;

/// <summary>
/// Every model type of the Model, and the controller's own data types, as a value: a filled instance travels through MemoryPack whole
/// (the wire types), every member counts in a comparison, and a copy is equal and apart, down to
/// its lists and its parts.
/// </summary>
[TestFixture]
public sealed class ProofTypeValueTests
{
    #region Constants

    private static readonly Guid GUID = new("6f1c2e9a-0b3d-4c55-9e1a-2d7f80a4c311");

    #endregion

    #region Sources

    private static IEnumerable<TestCaseData> Models()
    {
        // The controller's own data types (what its packages and a run's ledger hold) beside the Model's.
        return typeof(ProofExportCheckData).Assembly.GetTypes()
            .Concat(typeof(ProofLedgerData).Assembly.GetTypes().Where(type => type.Name.EndsWith("Data", StringComparison.Ordinal)))
            .Where(type => type.IsSubclassOf(typeof(ModelBase)) && !type.IsAbstract)
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .Select(type => new TestCaseData(type).SetName($"{{m}}({type.Name})"));
    }

    private static IEnumerable<TestCaseData> WireModels()
    {
        return Models().Where(data => IsWire((Type)data.Arguments[0]!));
    }

    #endregion

    #region Value Tests

    [TestCaseSource(nameof(Models))]
    public void ACopyIsEqualAndApartTest(Type type)
    {
        var model = Filled(type, 0);
        var copy = model.Clone();

        Assert.Multiple(() =>
        {
            Assert.That(copy, Is.Not.SameAs(model));
            Assert.That(copy.GetType(), Is.EqualTo(type), "the copy is of the type itself");
            Assert.That(copy.Is(model), Is.True);
            Assert.That(model.Is(copy), Is.True);

            // A list or a part of the copy changed leaves the original as it was.
            foreach (var property in Settable(type).Where(property => !IsScalar(property.PropertyType)))
            {
                var held = property.GetValue(copy);
                Change(held, property.PropertyType);
                Assert.That(model.Is(Filled(type, 0)), Is.True, $"{type.Name}.{property.Name}: the copy shares it with the original");
            }
        });
    }

    [TestCaseSource(nameof(Models))]
    public void EveryMemberCountsInAComparisonTest(Type type)
    {
        var model = Filled(type, 0);

        Assert.Multiple(() =>
        {
            Assert.That(model.Is(Filled(type, 0)), Is.True, "two models filled alike are equal");
            Assert.That(model.Is((ModelBase)Activator.CreateInstance(type)!), Is.False, "a filled model is not a new one");

            foreach (var property in Settable(type))
            {
                var changed = Filled(type, 0);
                property.SetValue(changed, Other(property.GetValue(changed), property.PropertyType));
                Assert.That(changed.Is(model), Is.False, $"{type.Name}.{property.Name} does not count in the comparison");
            }
        });
    }

    [TestCaseSource(nameof(WireModels))]
    public void AFilledModelTravelsWholeTest(Type type)
    {
        var model = Filled(type, 0);
        var bytes = MemoryPackSerializer.Serialize(type, model);
        var read = (ModelBase)MemoryPackSerializer.Deserialize(type, bytes)!;

        Assert.Multiple(() =>
        {
            Assert.That(read.Is(model), Is.True);
            Assert.That(MemoryPackSerializer.Serialize(type, model.Clone()), Is.EqualTo(bytes), "equal values are the same bytes");
            Assert.That(((ModelBase)MemoryPackSerializer.Deserialize(type, MemoryPackSerializer.Serialize(type, Activator.CreateInstance(type)))!).Is((ModelBase)Activator.CreateInstance(type)!), Is.True, "a new model travels as it is");
        });
    }

    [Test]
    public void EveryModelIsSealedTest()
    {
        var models = typeof(ProofExportCheckData).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(ModelBase))).ToList();

        Assert.That(models, Has.Count.GreaterThan(70));
        Assert.That(models.Where(type => !type.IsSealed).Select(type => type.Name), Is.Empty);
    }

    #endregion

    #region Tools

    private static bool IsWire(Type type)
    {
        return type.GetCustomAttributes(inherit: false).Any(attribute => attribute.GetType().Name == "MemoryPackableAttribute");
    }

    private static IEnumerable<PropertyInfo> Settable(Type type)
    {
        return type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(property => property.CanWrite && property.DeclaringType == type);
    }

    private static bool IsScalar(Type type)
    {
        var value = Nullable.GetUnderlyingType(type) ?? type;
        return value.IsPrimitive || value.IsEnum || value == typeof(string) || value == typeof(Guid);
    }

    /// <summary>A model with every member set to a value no new instance holds.</summary>
    private static ModelBase Filled(Type type, int depth)
    {
        var model = (ModelBase)Activator.CreateInstance(type)!;
        foreach (var property in Settable(type))
            property.SetValue(model, Value(property.PropertyType, property.Name, depth));

        return model;
    }

    private static object Value(Type type, string name, int depth)
    {
        var value = Nullable.GetUnderlyingType(type) ?? type;
        if (value == typeof(string))
            return $"{name}-v";

        if (value == typeof(int))
            return 7;

        if (value == typeof(long))
            return 8L;

        if (value == typeof(double))
            return 0.5;

        if (value == typeof(bool))
            return true;

        if (value == typeof(Guid))
            return GUID;

        if (value.IsEnum)
            return Enum.GetValues(value).Cast<object>().Last();

        if (value.IsGenericType && value.GetGenericTypeDefinition() == typeof(List<>))
        {
            var element = value.GetGenericArguments()[0];
            var list = (IList)Activator.CreateInstance(value)!;
            if (element == typeof(string))
            {
                list.Add($"{name}-a");
                list.Add($"{name}-b");
            }
            else if (IsScalar(element))
            {
                list.Add(Value(element, name, depth));
            }
            else
            {
                list.Add(Filled(element, depth + 1));
            }

            return list;
        }

        if (value.IsSubclassOf(typeof(ModelBase)))
            return Filled(value, depth + 1);

        throw new InvalidOperationException($"a member of a type the test does not know: {type.Name}");
    }

    private static object? Other(object? current, Type type)
    {
        var value = Nullable.GetUnderlyingType(type) ?? type;
        switch (current)
        {
            case null:
                return Value(type, "other", 1);
            case string text:
                return text + "x";
            case int number:
                return number + 1;
            case long number:
                return number + 1;
            case double number:
                return number + 0.25;
            case bool flag:
                return !flag;
            case Guid:
                return Guid.Empty;
            case Enum:
                return Enum.GetValues(value).Cast<object>().First();
            case IList list:
                var copy = (IList)Activator.CreateInstance(value)!;
                foreach (var item in list)
                    copy.Add(item);

                copy.Add(value.GetGenericArguments()[0] == typeof(string) ? "more" : Activator.CreateInstance(value.GetGenericArguments()[0]));
                return copy;
            case ModelBase:
                return Activator.CreateInstance(value);
            default:
                throw new InvalidOperationException($"a member of a type the test does not know: {type.Name}");
        }
    }

    private static void Change(object? held, Type type)
    {
        switch (held)
        {
            case IList list when (Nullable.GetUnderlyingType(type) ?? type).GetGenericArguments()[0] == typeof(string):
                list.Add("changed");
                break;
            case IList list:
                list.Add(Activator.CreateInstance(type.GetGenericArguments()[0]));
                break;
            case ModelBase model:
                var property = Settable(model.GetType()).First();
                property.SetValue(model, Other(property.GetValue(model), property.PropertyType));
                break;
        }
    }

    #endregion
}
