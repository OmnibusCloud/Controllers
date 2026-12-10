using System.Reflection;
using System.Text.Json;
using MemoryPack;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Challenge;
using OutWit.Controller.AI.Proof.Model.Manifest;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Model;

/// <summary>
/// Holds the wire layout of every MemoryPack type of the Model, member by member: the order, the
/// name, the type and the default of each. A failing case means a member was inserted, appended,
/// reordered, renamed, retyped, removed, or given another default: a wire change for a deployed
/// fleet and for every application built against the package. No such change is compatible on its
/// own, appending included: MemoryPack in its default mode reads a payload of fewer members than
/// its reader knows (the missing ones arrive as their type's default, never the property's
/// initializer) and throws on a payload of more. A published layout changes only behind a version
/// fence, so that no reader of the old layout is ever handed the new one.
/// </summary>
[TestFixture]
public sealed class ProofModelWireLayoutTests
{
    #region Constants

    /// <summary>Set to a file path to have the current layout written there (to move the baseline on purpose).</summary>
    private const string WRITE_BASELINE_VARIABLE = "WITAI_PROOF_WRITE_WIRE_BASELINE";

    /// <summary>
    /// How many members each type has in its first layout: every sender has those. A member past
    /// them is one a sender may not have, and it starts at its type's default.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, int> FIRST_LAYOUT_MEMBERS = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        [nameof(ProofBatchData)] = 14,
        [nameof(ProofCapData)] = 5,
        [nameof(ProofCapsData)] = 2,
        [nameof(ProofCertificateArchiveData)] = 4,
        [nameof(ProofCertificateAxiomsData)] = 3,
        [nameof(ProofCertificateChallengeData)] = 8,
        [nameof(ProofCertificateCheckData)] = 2,
        [nameof(ProofCertificateClaimData)] = 4,
        [nameof(ProofCertificateComparatorData)] = 5,
        [nameof(ProofCertificateCompiledData)] = 3,
        [nameof(ProofCertificateData)] = 12,
        [nameof(ProofCertificateDimensionsData)] = 5,
        [nameof(ProofCertificateExecutionData)] = 4,
        [nameof(ProofCertificateExportData)] = 8,
        [nameof(ProofCertificateFastData)] = 9,
        [nameof(ProofCertificateFullData)] = 5,
        [nameof(ProofCertificateInputsData)] = 4,
        [nameof(ProofCertificateKernelData)] = 5,
        [nameof(ProofCertificateKernelsData)] = 3,
        [nameof(ProofCertificateNanodaData)] = 4,
        [nameof(ProofCertificateProfileData)] = 4,
        [nameof(ProofCertificateRecheckData)] = 8,
        [nameof(ProofCertificateRecipeStepData)] = 7,
        [nameof(ProofCertificateRefusalData)] = 3,
        [nameof(ProofCertificateSourceData)] = 3,
        [nameof(ProofCertificateStagesData)] = 2,
        [nameof(ProofCertificateStateData)] = 12,
        [nameof(ProofCertificateStatementCheckData)] = 12,
        [nameof(ProofCertificateStatementData)] = 4,
        [nameof(ProofCertificateToolchainData)] = 2,
        [nameof(ProofCertificateVariableData)] = 2,
        [nameof(ProofCertificateVerificationData)] = 15,
        [nameof(ProofCertificateVersionsData)] = 6,
        [nameof(ProofChallengeCatalogueData)] = 3,
        [nameof(ProofChallengeData)] = 7,
        [nameof(ProofChallengeModuleData)] = 3,
        [nameof(ProofChallengeOptionData)] = 2,
        [nameof(ProofCheckOptionsData)] = 8,
        [nameof(ProofCheckPreflightData)] = 22,
        [nameof(ProofCountData)] = 2,
        [nameof(ProofEndingData)] = 3,
        [nameof(ProofErrorData)] = 3,
        [nameof(ProofExportCheckData)] = 18,
        [nameof(ProofExportMetaData)] = 7,
        [nameof(ProofItemData)] = 7,
        [nameof(ProofProfileArchiveData)] = 4,
        [nameof(ProofProfileAssetData)] = 3,
        [nameof(ProofProfileCacheData)] = 5,
        [nameof(ProofProfileData)] = 8,
        [nameof(ProofProfileEnvironmentData)] = 4,
        [nameof(ProofProfileKindData)] = 2,
        [nameof(ProofProfileLeanData)] = 3,
        [nameof(ProofProfileLtarData)] = 3,
        [nameof(ProofProfileMathlibData)] = 2,
        [nameof(ProofRefusalData)] = 7,
        [nameof(ProofReplayManifestCompiledData)] = 4,
        [nameof(ProofReplayManifestData)] = 9,
        [nameof(ProofReplayManifestExportData)] = 6,
        [nameof(ProofReplayManifestModuleData)] = 5,
        [nameof(ProofReplayManifestProjectData)] = 3,
        [nameof(ProofReplayManifestSourcesData)] = 2,
        [nameof(ProofReplayOptionsData)] = 5,
        [nameof(ProofReplayPreflightData)] = 16,
        [nameof(ProofResultBatchData)] = 11,
        [nameof(ProofResultData)] = 16,
        [nameof(ProofRowAnswerData)] = 8,
        [nameof(ProofRowConfirmationData)] = 5,
        [nameof(ProofRowStateData)] = 9,
        [nameof(ProofRuntimeDiagnosticsData)] = 13,
        [nameof(ProofStepData)] = 10,
        [nameof(ProofTheoremData)] = 2,
        [nameof(ProofVerificationPackageData)] = 18,
        [nameof(ProofVerificationResultData)] = 17
    };

    #endregion

    #region Layout Tests

    [Test]
    public void TheWireLayoutIsTheBaselinesMemberByMemberTest()
    {
        var current = ProofModelWireLayout.Describe(ProofTestPaths.ModelVersion());

        if (Environment.GetEnvironmentVariable(WRITE_BASELINE_VARIABLE) is { Length: > 0 } target)
            File.WriteAllText(target, current + "\n");

        using var baseline = JsonDocument.Parse(File.ReadAllBytes(BaselinePath()));
        var expected = baseline.RootElement.GetProperty("types").EnumerateObject()
            .ToDictionary(type => type.Name, type => type.Value.EnumerateArray().Select(member => member.GetString()!).ToList(), StringComparer.Ordinal);
        var actual = ProofModelWireLayout.Types()
            .ToDictionary(type => type.Name, type => ProofModelWireLayout.Members(type).Select(member => member.ToString()).ToList(), StringComparer.Ordinal);

        Assert.Multiple(() =>
        {
            Assert.That(actual.Keys, Is.EquivalentTo(expected.Keys), "a MemoryPack type was added to the Model or removed from it: the baseline lists every one");
            foreach (var (type, members) in actual)
            {
                if (expected.TryGetValue(type, out var pinned))
                    Assert.That(members, Is.EqualTo(pinned), $"{type}: a member's order, name, type or default differs from the baseline, or a member was added. A published layout changes only behind a version fence (appending is no compatible change: an older reader throws on the newer payload); then update wire-layout.baseline.json in the same commit. The current layout:\n{current}");
            }
        });
    }

    [Test]
    public void MemberOrdersAreContiguousFromZeroTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var type in ProofModelWireLayout.Types())
            {
                var members = ProofModelWireLayout.Members(type);
                Assert.That(members, Is.Not.Empty, $"{type.Name}: a wire type without members");
                Assert.That(members.Select(member => member.Order), Is.EqualTo(Enumerable.Range(0, members.Count)), $"{type.Name}: orders must be contiguous from 0");
            }
        });
    }

    [Test]
    public void EveryPublicPropertyOfAWireTypeIsOnTheWireTest()
    {
        // A property that can be set and has no order is not sent: a value that looks whole on one
        // side and arrives without a part of it on the other.
        Assert.Multiple(() =>
        {
            foreach (var type in ProofModelWireLayout.Types())
            {
                var settable = type.GetProperties().Where(property => property.DeclaringType == type && property.CanWrite).Select(property => property.Name);
                Assert.That(ProofModelWireLayout.Members(type).Select(member => member.Name), Is.EquivalentTo(settable), type.Name);
            }
        });
    }

    [Test]
    public void BaselineMatchesTheModelVersionTest()
    {
        using var baseline = JsonDocument.Parse(File.ReadAllBytes(BaselinePath()));

        Assert.That(ProofTestPaths.ModelVersion(), Is.EqualTo(baseline.RootElement.GetProperty("modelVersion").GetString()), "the Model csproj version and the baseline's modelVersion must agree");
    }

    [Test]
    public void AMemberASenderMayNotHaveStartsAtItsTypesDefaultTest()
    {
        var nullability = new NullabilityInfoContext();

        Assert.Multiple(() =>
        {
            foreach (var type in ProofModelWireLayout.Types())
            {
                if (!FIRST_LAYOUT_MEMBERS.TryGetValue(type.Name, out var first))
                {
                    Assert.Fail($"{type.Name}: a wire type without the member count of its first layout");
                    continue;
                }

                Assert.That(ProofModelWireLayout.Members(type), Has.Count.GreaterThanOrEqualTo(first), $"{type.Name}: a member of its first layout was removed");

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

    [Test]
    public void ANewerSendersPayloadIsRefusedTest()
    {
        // The payload of a sender whose verdict has one member more (a false appended): a reader of
        // this layout throws instead of reading the members it knows.
        var bytes = MemoryPackSerializer.Serialize(new ProofExportCheckData());
        var members = ProofModelWireLayout.Members(typeof(ProofExportCheckData)).Count;
        Assert.That(bytes[0], Is.EqualTo(members), "a payload starts with its count of members");

        var newer = bytes.Concat(new byte[1]).ToArray();
        newer[0] = (byte)(members + 1);

        Assert.Throws<MemoryPackSerializationException>(() => MemoryPackSerializer.Deserialize<ProofExportCheckData>(newer));
    }

    #endregion

    #region Tools

    private static string BaselinePath()
    {
        return Path.Combine(ProofTestPaths.TestsFolder(), "Model", "wire-layout.baseline.json");
    }

    #endregion
}
