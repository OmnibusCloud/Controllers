using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Diagnostics;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Documents;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Engine.Data.Attributes;

namespace OutWit.Controller.AI.Proof.Tests.Diagnostics;

/// <summary>
/// The capabilities document as the controller states it: taken by its schema with a pool and without; its
/// versions, profile and needs those of this build and of the activities themselves; the kernels those this
/// version runs.
/// </summary>
[TestFixture]
public sealed class ProofCapabilitiesTests
{
    #region Constants

    private const long MEBIBYTE = 1L << 20;

    private static readonly ProofPoolData POOL = new() { Nodes = 7, WithProfile = [ProofCountData.Of(ProofProfilePins.ID, 4)] };

    #endregion

    #region Document Tests

    [Test]
    public void TheDocumentIsTakenByItsSchemaTest()
    {
        var schema = ProofDocumentRun.Schema(ProofDocumentWords.CAPABILITIES);

        Assert.Multiple(() =>
        {
            Assert.That(schema.IsValid(Document(null)), Is.True);
            Assert.That(schema.IsValid(Document(POOL)), Is.True);
            Assert.That(Document(null).GetProperty("pool").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(Document(POOL).GetProperty("pool").GetRawText(), Is.EqualTo($"{{\"nodes\":7,\"with_profile\":{{\"{ProofProfilePins.ID}\":4}},\"with_cap_free\":null}}"));
        });
    }

    [Test]
    public void TheVersionsAreThoseOfThisBuildTest()
    {
        var document = Document(null);
        var model = File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), "Proof", "OutWit.Controller.AI.Proof.Model", "OutWit.Controller.AI.Proof.Model.csproj"));

        Assert.That(document.GetProperty("controller").GetString(), Is.EqualTo(ControllerBuildInfo.VERSION));
        Assert.That(document.GetProperty("model").GetString(), Is.EqualTo(Regex.Match(model, "<Version>(?<version>[^<]+)</Version>").Groups["version"].Value));
    }

    [Test]
    public void TheProfileIsThePinnedOneTest()
    {
        var check = Document(null).GetProperty("profiles").GetProperty("check");

        Assert.Multiple(() =>
        {
            Assert.That(check.GetProperty("id").GetString(), Is.EqualTo(ProofProfilePins.ID));
            Assert.That(check.GetProperty("lean").GetString(), Is.EqualTo(ProofProfilePins.LEAN_VERSION));
            Assert.That(check.GetProperty("mathlib").GetString(), Is.EqualTo(ProofProfilePins.MATHLIB_COMMIT));
            Assert.That(check.GetProperty("asset_sha256").GetString(), Is.EqualTo(ProofProfilePins.Library.Archive.Sha256));
            Assert.That(check.GetProperty("asset_bytes").GetInt64(), Is.EqualTo(ProofProfilePins.Library.Archive.Bytes));
        });
    }

    [Test]
    public void TheKernelsAreLeansInCompareAndNanodaInKernelTest()
    {
        var kernels = Document(null).GetProperty("kernels").EnumerateArray()
            .Select(kernel => (kernel.GetProperty("name").GetString(), kernel.GetProperty("version").GetString(), kernel.GetProperty("verification").GetString(), kernel.GetProperty("threads").GetInt32()))
            .ToList();

        Assert.That(kernels, Is.EqualTo(new[]
        {
            (ProofDocumentWords.KERNEL_LEAN, ProofProfilePins.LEAN_VERSION, ProofResultWords.COMPARE, 1),
            (ProofDocumentWords.KERNEL_NANODA, "0.4.17", ProofResultWords.KERNEL, 4)
        }));
    }

    [Test]
    public void NanodasKernelIsTheOneAKernelCopyRunsTest()
    {
        var nanoda = ProofCapabilities.Nanoda;

        Assert.Multiple(() =>
        {
            Assert.That(nanoda.Program, Is.EqualTo(OutWit.Controller.AI.Proof.Replay.ProofKernelRun.PROGRAM));
            Assert.That(nanoda.Threads, Is.EqualTo(OutWit.Controller.AI.Proof.Replay.ProofKernelRun.THREADS));
            Assert.That(OutWit.Controller.AI.Proof.Replay.ProofKernelEndings.VERIFIER, Is.EqualTo(nanoda.Program + " " + nanoda.Version));
        });
    }

    [Test]
    public void TheUnitIsTheOneTheNodesMeasureInTest()
    {
        Assert.That(Document(null).GetProperty("benchmark_unit").GetString(), Is.EqualTo(ProofBenchmark.UNIT));
    }

    #endregion

    #region Need Tests

    [Test]
    public void TheNeedsAreThoseTheActivitiesStateTest()
    {
        var stated = Document(null).GetProperty("node").GetProperty("activities").EnumerateArray()
            .ToDictionary(need => need.GetProperty("activity").GetString()!, need => need.GetProperty("memory_bytes").GetInt64());

        // Every activity a machine is chosen for by its memory, found in the assembly and not in a list.
        var required = typeof(WitActivityProofCheckBatch).Assembly.GetTypes()
            .Where(type => type.GetCustomAttribute<RequiresResourcesAttribute>() is { MinRamMb: > 0 })
            .ToDictionary(type => "Proof." + type.Name["WitActivityProof".Length..], type => type.GetCustomAttribute<RequiresResourcesAttribute>()!.MinRamMb * MEBIBYTE);

        Assert.That(stated, Is.EquivalentTo(required));
        Assert.That(stated, Has.Count.EqualTo(10), "check, challenge exports, confirmations, preparation, both verifications of the full stage and the replay's one that runs either, and the compiled form's three");
    }

    #endregion

    #region Tools

    private static JsonElement Document(ProofPoolData? pool)
    {
        return ProofDocumentRun.Parse(ProofDocumentRun.Text(stream => ProofCapabilitiesWriter.Write(stream, ProofCapabilities.Of(pool))));
    }

    #endregion
}
