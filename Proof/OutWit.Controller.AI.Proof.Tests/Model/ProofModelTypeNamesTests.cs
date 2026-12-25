using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Variables;

namespace OutWit.Controller.AI.Proof.Tests.Model;

/// <summary>
/// The names by which the Model's types travel. MemoryPack writes no type, but the engine and the server name a type by
/// its namespace, its name and its assembly where a value's type has to be told: a job's parameter, a variable a server
/// keeps, a type of the published documents. Such a name is of the wire: a type moved to another namespace is not found
/// by an application built against the package as it is, nor by a server that kept the variable. So the names are
/// written out here, and are changed only with the Model's next major version. The published schema names an enumeration
/// without its assembly.
/// </summary>
[TestFixture]
public sealed class ProofModelTypeNamesTests
{
    #region Constants

    private const string SCHEMA = "proof.schema.json";

    private const string TYPE_MEMBER = "x-oc-clr";

    private static readonly IReadOnlyList<string> NAMES =
    [
        "OutWit.Controller.AI.Proof.Model.ProofBatchData, OutWit.Controller.AI.Proof.Model",
        "OutWit.Controller.AI.Proof.Model.ProofCapData, OutWit.Controller.AI.Proof.Model",
        "OutWit.Controller.AI.Proof.Model.ProofCapState",
        "OutWit.Controller.AI.Proof.Model.ProofCapVerification",
        "OutWit.Controller.AI.Proof.Model.ProofCheckOptionsData, OutWit.Controller.AI.Proof.Model",
        "OutWit.Controller.AI.Proof.Model.ProofCheckPreflightData, OutWit.Controller.AI.Proof.Model",
        "OutWit.Controller.AI.Proof.Model.ProofConfirm",
        "OutWit.Controller.AI.Proof.Model.ProofCountData, OutWit.Controller.AI.Proof.Model",
        "OutWit.Controller.AI.Proof.Model.ProofForm",
        "OutWit.Controller.AI.Proof.Model.ProofProfileState",
        "OutWit.Controller.AI.Proof.Model.ProofRefusalData, OutWit.Controller.AI.Proof.Model",
        "OutWit.Controller.AI.Proof.Model.ProofReplayOptionsData, OutWit.Controller.AI.Proof.Model",
        "OutWit.Controller.AI.Proof.Model.ProofReplayPreflightData, OutWit.Controller.AI.Proof.Model",
        "OutWit.Controller.AI.Proof.Model.ProofResultBatchData, OutWit.Controller.AI.Proof.Model",
        "OutWit.Controller.AI.Proof.Model.ProofRuntimeDiagnosticsData, OutWit.Controller.AI.Proof.Model",
        "OutWit.Controller.AI.Proof.Model.ProofStages",
        "OutWit.Controller.AI.Proof.Model.ProofVerificationPackageData, OutWit.Controller.AI.Proof.Model",
        "OutWit.Controller.AI.Proof.Model.ProofVerificationResultData, OutWit.Controller.AI.Proof.Model"
    ];

    #endregion

    #region Name Tests

    [Test]
    public void EveryTypeThatTravelsByItsNameHasTheNameItHadTest()
    {
        Assert.That(OfTheVariables().Concat(OfTheSchema()).Distinct().Order(StringComparer.Ordinal), Is.EqualTo(NAMES));
    }

    [Test]
    public void EveryNameIsATypeOfTheModelTest()
    {
        Assert.That(NAMES.Where(name => typeof(ProofBatchData).Assembly.GetType(name.Split(',')[0]) is not { } type || (name.Contains(',') ? NameOf(type) != name : !type.IsEnum)), Is.Empty);
    }

    #endregion

    #region Tools

    /// <summary>The Model's types a variable of a job holds, alone or in a collection.</summary>
    private static IEnumerable<string> OfTheVariables()
    {
        return typeof(WitVariableProofBatch).Assembly.GetTypes()
            .Where(type => type.Namespace == typeof(WitVariableProofBatch).Namespace && !type.IsAbstract)
            .SelectMany(Arguments)
            .Where(type => type.Assembly == typeof(ProofBatchData).Assembly)
            .Select(NameOf);
    }

    /// <summary>The types the published schema of the script's parameters and results names.</summary>
    private static IEnumerable<string> OfTheSchema()
    {
        using var schema = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(ProofTestPaths.SolutionRoot(), "Proof", "OutWit.Controller.AI.Proof.Model", "Documents", SCHEMA)));
        return [.. Named(schema.RootElement)];
    }

    private static IEnumerable<string> Named(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject().SelectMany(member => member.Name == TYPE_MEMBER ? [member.Value.GetString()!] : Named(member.Value)),
            JsonValueKind.Array => element.EnumerateArray().SelectMany(Named),
            _ => []
        };
    }

    /// <summary>Every type argument of a type's bases, down to the deepest.</summary>
    private static IEnumerable<Type> Arguments(Type type)
    {
        for (var current = type.BaseType; current != null; current = current.BaseType)
        {
            foreach (var argument in current.GetGenericArguments())
            {
                yield return argument;
                foreach (var inner in argument.GetGenericArguments())
                    yield return inner;
            }
        }
    }

    private static string NameOf(Type type)
    {
        return $"{type.FullName}, {type.Assembly.GetName().Name}";
    }

    #endregion
}
