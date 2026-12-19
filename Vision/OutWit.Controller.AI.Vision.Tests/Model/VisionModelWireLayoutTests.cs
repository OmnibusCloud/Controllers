using System.Reflection;
using System.Text.Json;
using MemoryPack;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Model;

/// <summary>
/// Holds the wire layout of every MemoryPack type of the Model, member by member: the order, the name,
/// the type and the default of each. A failing case means a member was inserted, appended, reordered,
/// renamed, retyped, removed, or given another default: a wire change for a deployed fleet and for every
/// application built against the package. No such change is compatible on its own, appending included:
/// MemoryPack in its default mode reads a payload of fewer members than its reader knows (the missing
/// ones arrive as their type's default) and throws on a payload of more. A published layout changes
/// only behind a version fence; and a member a sender may not have starts at its type's default and,
/// when it is a reference, is declared nullable.
/// </summary>
[TestFixture]
public sealed class VisionModelWireLayoutTests
{
    #region Constants

    /// <summary>Set to a file path to have the current layout written there (to move the baseline on purpose).</summary>
    private const string WRITE_BASELINE_VARIABLE = "WITAI_VISION_WRITE_WIRE_BASELINE";

    /// <summary>
    /// How many members each type has in its first layout: every sender has those, so they may start at
    /// anything (the sampling rate of a run's options starts at the default rate). The counts are frozen
    /// at the layout of 1.0.0, the package's first release: from that release on, a member past them comes
    /// only behind a version fence, and it starts at its type's default.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, int> FIRST_LAYOUT_MEMBERS = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        [nameof(VisionCategoryData)] = 3,
        [nameof(VisionCountData)] = 2,
        [nameof(VisionInstanceData)] = 2,
        [nameof(VisionInventoryEntryData)] = 3,
        [nameof(VisionLedgerAnswerData)] = 9,
        [nameof(VisionLedgerChunkData)] = 17,
        [nameof(VisionLedgerData)] = 16,
        [nameof(VisionLedgerFanOutData)] = 6,
        [nameof(VisionLedgerFrameData)] = 5,
        [nameof(VisionLedgerObjectData)] = 2,
        [nameof(VisionLedgerVersionsData)] = 6,
        [nameof(VisionManifestData)] = 6,
        [nameof(VisionOptionsData)] = 9,
        [nameof(VisionParameterData)] = 2,
        [nameof(VisionPreflightData)] = 18,
        [nameof(VisionRefusalData)] = 2
    };

    #endregion

    #region Layout Tests

    [Test]
    public void TheWireLayoutIsTheBaselinesMemberByMemberTest()
    {
        var current = VisionModelWireLayout.Describe(ModelVersion());

        if (Environment.GetEnvironmentVariable(WRITE_BASELINE_VARIABLE) is { Length: > 0 } target)
            File.WriteAllText(target, current + "\n");

        using var baseline = JsonDocument.Parse(File.ReadAllBytes(BaselinePath()));
        var expected = baseline.RootElement.GetProperty("types").EnumerateObject()
            .ToDictionary(type => type.Name, type => type.Value.EnumerateArray().Select(member => member.GetString()!).ToList(), StringComparer.Ordinal);
        var actual = VisionModelWireLayout.Types()
            .ToDictionary(type => type.Name, type => VisionModelWireLayout.Members(type).Select(member => member.ToString()).ToList(), StringComparer.Ordinal);

        Assert.Multiple(() =>
        {
            Assert.That(actual.Keys, Is.EquivalentTo(expected.Keys), "a MemoryPack type was added to the Model or removed from it: the baseline lists every one");
            foreach (var (type, members) in actual)
            {
                if (expected.TryGetValue(type, out var pinned))
                    Assert.That(members, Is.EqualTo(pinned), $"{type}: a member's order, name, type or default differs from the baseline. The current layout:\n{current}");
            }
        });
    }

    [Test]
    public void EveryWireTypeHasItsFrozenCountTest()
    {
        Assert.That(VisionModelWireLayout.Types().Select(type => type.Name), Is.EquivalentTo(FIRST_LAYOUT_MEMBERS.Keys));
    }

    [Test]
    public void MemberOrdersAreContiguousFromZeroTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var type in VisionModelWireLayout.Types())
            {
                var members = VisionModelWireLayout.Members(type);
                Assert.That(members, Is.Not.Empty, $"{type.Name}: a wire type without members");
                Assert.That(members.Select(member => member.Order), Is.EqualTo(Enumerable.Range(0, members.Count)), $"{type.Name}: orders must be contiguous from 0");
            }
        });
    }

    [Test]
    public void EveryPublicPropertyOfAWireTypeIsOnTheWireTest()
    {
        // A property without an order is not sent: a value that looks whole on one side and arrives
        // without a part of it on the other.
        Assert.Multiple(() =>
        {
            foreach (var type in VisionModelWireLayout.Types())
            {
                var settable = type.GetProperties().Where(property => property.DeclaringType == type && property.CanWrite).Select(property => property.Name);
                Assert.That(VisionModelWireLayout.Members(type).Select(member => member.Name), Is.EquivalentTo(settable), type.Name);
            }
        });
    }

    [Test]
    public void BaselineMatchesTheModelVersionTest()
    {
        using var baseline = JsonDocument.Parse(File.ReadAllBytes(BaselinePath()));

        Assert.That(ModelVersion(), Is.EqualTo(baseline.RootElement.GetProperty("modelVersion").GetString()), "the Model csproj version and the baseline's modelVersion must agree");
    }

    [Test]
    public void AMemberASenderMayNotHaveStartsAtItsTypesDefaultTest()
    {
        var nullability = new NullabilityInfoContext();

        Assert.Multiple(() =>
        {
            foreach (var type in VisionModelWireLayout.Types())
            {
                if (!FIRST_LAYOUT_MEMBERS.TryGetValue(type.Name, out var first))
                {
                    Assert.Fail($"{type.Name}: a wire type without the member count of its first layout");
                    continue;
                }

                Assert.That(VisionModelWireLayout.Members(type), Has.Count.GreaterThanOrEqualTo(first), $"{type.Name}: a member of its first layout was removed");

                var instance = Activator.CreateInstance(type)!;
                foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (property.GetCustomAttribute<MemoryPackOrderAttribute>() is not { } order || order.Order < first)
                        continue;

                    var value = property.GetValue(instance);
                    if (property.PropertyType.IsValueType)
                    {
                        Assert.That(value, Is.EqualTo(Activator.CreateInstance(property.PropertyType)), $"{type.Name}.{property.Name}: a member a sender may not have starts at its type's default");
                        continue;
                    }

                    Assert.That(value, Is.Null, $"{type.Name}.{property.Name}: a member a sender may not have arrives null from that sender, so it starts null");
                    Assert.That(nullability.Create(property).ReadState, Is.EqualTo(NullabilityState.Nullable), $"{type.Name}.{property.Name}: a reference member a sender may not have is declared nullable");
                }
            }
        });
    }

    #endregion

    #region Round Trip Tests

    [Test]
    public void EveryGoldenLedgerRoundTripsThroughMemoryPackAndComparesByValueTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var name in VisionGoldenRuns.NAMES)
            {
                var ledger = VisionGoldenRuns.Of(name).Ledger;
                var back = MemoryPackSerializer.Deserialize<VisionLedgerData>(MemoryPackSerializer.Serialize(ledger))!;

                Assert.That(back.Is(ledger), Is.True, name);
                Assert.That(back.Clone().Is(ledger), Is.True, $"{name}: a clone");
                Assert.That(back.Chunks[0].Frames.Count, Is.EqualTo(32), name);
            }
        });
    }

    [Test]
    public void APreflightRoundTripsAndANewerPayloadIsRefusedTest()
    {
        var preflight = VisionPreflightRules.Evaluate(VisionPreflightRulesTests.Inventory(), VisionManifestReader.Read(VisionManifestWriter.Write(VisionGoldenFrames.Manifest())),
            VisionPreflightRulesTests.Options());
        var bytes = MemoryPackSerializer.Serialize(preflight);
        var newer = MemoryPackSerializer.Serialize(new VisionRefusalData()).Concat(new byte[4]).ToArray();
        newer[0]++;

        Assert.Multiple(() =>
        {
            Assert.That(MemoryPackSerializer.Deserialize<VisionPreflightData>(bytes)!.Is(preflight), Is.True);
            Assert.Throws<MemoryPackSerializationException>(() => MemoryPackSerializer.Deserialize<VisionRefusalData>(newer));
        });
    }

    [Test]
    public void ChangingAnyMemberBreaksTheComparisonTest()
    {
        var options = VisionPreflightRulesTests.Options();

        Assert.Multiple(() =>
        {
            Assert.That(Changed(options, other => other.FirstFrame = 2).Is(options), Is.False);
            Assert.That(Changed(options, other => other.LastFrame = 2).Is(options), Is.False);
            Assert.That(Changed(options, other => other.ResolutionX = 2).Is(options), Is.False);
            Assert.That(Changed(options, other => other.ResolutionY = 2).Is(options), Is.False);
            Assert.That(Changed(options, other => other.Samples = 2).Is(options), Is.False);
            Assert.That(Changed(options, other => other.Denoise = true).Is(options), Is.False);
            Assert.That(Changed(options, other => other.SamplingRate = 0.5).Is(options), Is.False);
            Assert.That(Changed(options, other => other.BatchSize = 48).Is(options), Is.False);
            Assert.That(Changed(options, other => other.Preview = true).Is(options), Is.False);
            Assert.That(options.Clone().Is(options), Is.True);
        });
    }

    #endregion

    #region Tools

    private static VisionOptionsData Changed(VisionOptionsData options, Action<VisionOptionsData> change)
    {
        var other = options.Clone();
        change(other);
        return other;
    }

    private static string BaselinePath()
    {
        return VisionTestPaths.Of("Vision/OutWit.Controller.AI.Vision.Tests/Model/wire-layout.baseline.json");
    }

    private static string ModelVersion()
    {
        var csproj = File.ReadAllText(VisionTestPaths.Of("Vision/OutWit.Controller.AI.Vision.Model/OutWit.Controller.AI.Vision.Model.csproj"));
        return System.Text.RegularExpressions.Regex.Match(csproj, @"<Version>([^<]+)</Version>").Groups[1].Value;
    }

    #endregion
}
