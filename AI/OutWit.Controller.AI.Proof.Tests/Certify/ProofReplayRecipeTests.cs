using System.Text.Json;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Documents;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// The recipe a certificate gives a reader, from runs through the server's activities (<see cref="ProofReplayDrive"/>):
/// every toolchain fetched, checked and unpacked on its platform; the solution's export got and checked in either form
/// (the compiled form's made from its files by the revision's exporter); Mathlib in a repository of its own; the
/// challenge's modules written, checked, elaborated and exported; both configurations written; the comparator and nanoda
/// of the pinned toolchain each repeating its verification. Every digest a step reads was checked before, on every
/// platform; the commands are the lines derived from the steps, every value quoted; no step names a path of the machine
/// that made it. A fast-only certificate and one whose <c>compare</c> did not complete have no recipe.
/// </summary>
[TestFixture]
public sealed class ProofReplayRecipeTests
{
    #region Recipe Tests

    [Test]
    public async Task TheExportFormsRecipeRunsFromAnEmptyFolderTest()
    {
        using var drive = new ProofReplayDrive();
        await drive.RunAsync(await drive.SubmitAsync());
        var certificate = await ProofReplayRunTests.Certified(drive);
        var steps = Steps(certificate);
        var export = certificate.GetProperty("inputs").GetProperty("export");
        var challenge = certificate.GetProperty("claim").GetProperty("challenge");
        var module = challenge.GetProperty("modules")[0];

        Assert.Multiple(() =>
        {
            Toolchains(certificate, steps);
            Assert.That(Checked(steps, "solution.ndjson"), Is.EqualTo(Text(export, "blob_sha256")), "the blob, not compressed, is the export: held to its digest");
            Assert.That(steps.Any(step => step.Program == "zstd"), Is.False, "nothing to unpack");
            Mathlib(certificate, steps);

            var written = steps.Single(step => step.Output == "challenge/Sample/Challenge.lean");
            Assert.That((written.Program, written.Arguments), Is.EqualTo(("printf", new List<string> { "%s", Text(module, "text") })), "the module written from the certificate, byte for byte");
            Assert.That(Checked(steps, "challenge/Sample/Challenge.lean"), Is.EqualTo(Text(module, "sha256")));

            var elaborated = steps.Single(step => step.Arguments.Contains("lean"));
            Assert.That(elaborated.Arguments, Is.EqualTo(new[] { "-d", "../mathlib4", "env", "lean", "-D", "autoImplicit=false", "-o", "Sample/Challenge.olean", "Sample/Challenge.lean" }));
            Assert.That((elaborated.Folder, elaborated.Program, Variables(elaborated)), Is.EqualTo(("challenge", "../lean-4.36.0/bin/lake", "LEAN_PATH=.")), "the revision's lake, the challenge's folder after Mathlib's");

            var exported = steps.Single(step => step.Arguments.Contains("leanexport"));
            Assert.That(exported.Arguments.Take(11), Is.EqualTo(new[] { "-d", "../mathlib4", "env", "leanexport", "Sample.Challenge", "--", "Quot", "Quot.mk", "Quot.lift", "Quot.ind", "sum_true" }));
            Assert.That(exported.Output, Is.EqualTo("../challenge.ndjson"));
            Assert.That(Checked(steps, "challenge.ndjson"), Is.EqualTo(Text(challenge, "export_sha256")), "the challenge's export held to the certificate's digest");
            Kernels(certificate, steps);
        });
    }

    [TestCase(ProofStages.Full)]
    [TestCase(ProofStages.Both)]
    public async Task TheCompiledFormsRecipeMakesTheExportFromTheFilesTest(ProofStages stages)
    {
        using var drive = new ProofReplayDrive();
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED), new ProofReplayOptionsData { Stages = stages });
        var certificate = await ProofReplayRunTests.Certified(drive);
        var steps = Steps(certificate);
        var files = Enumerable.Range(0, 6).Select(place => $"Sample/M{place}.olean").ToList();

        Assert.Multiple(() =>
        {
            Toolchains(certificate, steps);
            Assert.That(Checked(steps, "compiled.zip"), Is.EqualTo(Text(certificate.GetProperty("inputs").GetProperty("compiled"), "blob_sha256")));

            var unpacked = steps.Single(step => step.Program == "unzip");
            Assert.That(unpacked.Arguments, Is.EqualTo(new[] { "-q", "compiled.zip" }.Concat(files).Concat(["-d", "compiled"])), "the manifest's files only");
            foreach (var (file, place) in files.Select((file, place) => (file, place)))
                Assert.That(Checked(steps, "compiled/" + file), Is.EqualTo(ProofProfileSampleDigest(place)), file);

            Mathlib(certificate, steps);
            var made = steps.Single(step => step.Arguments.Contains("--ignore-missing"));
            Assert.That(made.Arguments.Take(12), Is.EqualTo(new[] { "-d", "../mathlib4", "env", "leanexport", "--ignore-missing", "Sample.M0", "--", "Quot", "Quot.mk", "Quot.lift", "Quot.ind", "sum_true" }));
            Assert.That(made.Arguments.Skip(7), Is.EqualTo(steps.Single(step => step.Arguments.Contains("Sample.Challenge") && step.Arguments.Contains("leanexport")).Arguments.Skip(6)),
                "the names the challenge is exported with");
            Assert.That((made.Folder, made.Output, Variables(made)), Is.EqualTo(("compiled", "../solution.ndjson", "LEAN_PATH=.")));
            Assert.That(steps.IndexOf(made), Is.GreaterThan(steps.FindIndex(step => step.Arguments.SequenceEqual(["exe", "cache", "get"]))), "after Mathlib's cache");
            Assert.That(Checked(steps, "solution.ndjson"), Is.EqualTo(Text(certificate.GetProperty("inputs").GetProperty("export"), "sha256")), "the export made held to the certificate's");
            Kernels(certificate, steps);
        });
    }

    [Test]
    public async Task AFastOnlyCertificateHasNoRecipeTest()
    {
        using var drive = new ProofReplayDrive();
        await drive.RunAsync(await drive.SubmitAsync(ProofRunWords.COMPILED), new ProofReplayOptionsData { Stages = ProofStages.Fast });
        var recheck = (await ProofReplayRunTests.Certified(drive)).GetProperty("recheck");

        Assert.Multiple(() =>
        {
            Assert.That(recheck.GetProperty("recipe").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(recheck.GetProperty("commands").GetArrayLength(), Is.Zero);
        });
    }

    [TestCase(ProofResultWords.MEMORY_INSUFFICIENT)]
    [TestCase(ProofResultWords.TIMEOUT)]
    public async Task ACertificateWhoseCompareDidNotCompleteHasNoRecipeTest(string ending)
    {
        using var drive = new ProofReplayDrive();
        drive.Answer = (_, package, _) => package is ProofVerificationPackageData { Verification: ProofResultWords.COMPARE } full
            ? new ProofReplayDrive.Said(ending == ProofResultWords.MEMORY_INSUFFICIENT
                ? new ProofVerificationResultData { Verification = full.Verification, Ticket = full.Ticket, FaultCode = ending, FaultMessage = "the machine cannot hold it" }
                : ProofReplayDrive.Failed(full, ending, "the wall-clock cap"))
            : null;
        await drive.RunAsync(await drive.SubmitAsync());
        var recheck = (await ProofReplayRunTests.Certified(drive)).GetProperty("recheck");

        Assert.Multiple(() =>
        {
            Assert.That(recheck.GetProperty("recipe").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(recheck.GetProperty("commands").GetArrayLength(), Is.Zero);
            Assert.That(recheck.GetProperty("measured_seconds").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    #endregion

    #region Line Tests

    [TestCase(ProofRunWords.EXPORT)]
    [TestCase(ProofRunWords.COMPILED)]
    public async Task EveryDigestAStepReadsWasCheckedBeforeOnEveryPlatformTest(string form)
    {
        using var drive = new ProofReplayDrive();
        await drive.RunAsync(await drive.SubmitAsync(form));

        Assert.That(Unchecked(Steps(await ProofReplayRunTests.Certified(drive))), Is.Empty);
    }

    [Test]
    public void AnArchiveOfManyFilesIsUnpackedInLinesEveryPlatformStartsTest()
    {
        var inputs = ProofReplaySamples.Inputs();
        var modules = Enumerable.Range(0, 3_000).Select(place => new OutWit.Controller.AI.Proof.Model.Manifest.ProofReplayManifestModuleData
        {
            Module = $"Project.Part{place % 40}.Section{place}.Module[{place}]", Olean = ProofDocumentSamples.Digest($"olean {place}"), Ir = ProofDocumentSamples.Digest($"ir {place}")
        }).ToList();
        inputs.Manifest.Form = ProofRunWords.COMPILED;
        inputs.Manifest.Export = null;
        inputs.Manifest.Compiled = new OutWit.Controller.AI.Proof.Model.Manifest.ProofReplayManifestCompiledData
        {
            BlobSha256 = ProofDocumentSamples.Digest("archive"), BlobBytes = 1_000, Archive = "zip", Modules = modules, SolutionModule = modules[^1].Module
        };
        var steps = ProofReplayRecipe.Steps(inputs, [], ProofDocumentSamples.Digest("the challenge's export"), ProofDocumentSamples.Digest("the export"), null, null)!;
        var unpacking = steps.Where(step => step.Program == "unzip").ToList();
        var files = modules.SelectMany(module => new[] { module.Module.Replace('.', '/') + ".olean", module.Module.Replace('.', '/') + ".ir" })
            .Select(path => path.Replace("[", "[[]", StringComparison.Ordinal)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(unpacking, Has.Count.GreaterThan(1), "6,000 files are more than one line takes");
            Assert.That(unpacking.Select(ProofCertificateCommand.Line).Max(line => line.Length), Is.LessThanOrEqualTo(ProofReplayRecipeSolution.MOST_LINE));
            Assert.That(unpacking.SelectMany(step => step.Arguments.Skip(2).SkipLast(2)), Is.EqualTo(files), "every file of the manifest once, in its order");
            Assert.That(unpacking.Select(step => (step.Arguments[0], step.Arguments[1], step.Arguments[^2], step.Arguments[^1])).Distinct(), Is.EqualTo(new[] { ("-q", "compiled.zip", "-d", "compiled") }));
            Assert.That(Unchecked(steps), Is.Empty);
        });
    }

    [Test]
    public void AnExportOfZstdIsCheckedPackedThenUnpackedTest()
    {
        var inputs = ProofReplaySamples.Inputs();
        var export = inputs.Manifest.Export!;
        var steps = ProofReplayRecipe.Steps(inputs, [], ProofDocumentSamples.Digest("the challenge's export"), export.Sha256, null, null)!;
        var unpacked = steps.Single(step => step.Program == "zstd");

        Assert.Multiple(() =>
        {
            Assert.That(Unchecked(steps), Is.Empty);
            Assert.That((unpacked.Arguments, unpacked.Inputs), Is.EqualTo((new List<string> { "-d", "-q", "-o", "solution.ndjson", "solution.ndjson.zst" }, new List<string> { export.BlobSha256 })));
            Assert.That(Checked(steps, "solution.ndjson.zst"), Is.EqualTo(export.BlobSha256), "the blob as uploaded");
            Assert.That(Checked(steps, "solution.ndjson"), Is.EqualTo(export.Sha256), "the export after decompression");
            Assert.That(steps.FindIndex(step => step.Checks?.Any(check => check.Path == "solution.ndjson") == true), Is.GreaterThan(steps.IndexOf(unpacked)));
        });
    }

    [TestCase(ProofRunWords.EXPORT)]
    [TestCase(ProofRunWords.COMPILED)]
    public async Task TheCommandsAreTheStepsLinesEveryValueQuotedTest(string form)
    {
        using var drive = new ProofReplayDrive();
        await drive.RunAsync(await drive.SubmitAsync(form, change: (_, challenge) => challenge["options"] = new Dictionary<string, object?> { ["autoImplicit"] = false, ["maxHeartbeats"] = 400000 }));
        var certificate = await ProofReplayRunTests.Certified(drive);
        var steps = Steps(certificate);
        var commands = certificate.GetProperty("recheck").GetProperty("commands").EnumerateArray().Select(line => line.GetString()!).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(commands, Is.EqualTo(steps.Select(ProofCertificateCommand.Line)), "one line a step, derived from it");
            foreach (var (step, line) in steps.Zip(commands))
            {
                var words = string.Join(' ', new[] { step.Program }.Concat(step.Arguments).Select(ProofCertificateCommand.Quoted));
                Assert.That(line, Does.Contain(words), "the program and its arguments, each quoted");
                Assert.That(ProofShellWords.Split(words), Is.EqualTo(new[] { step.Program }.Concat(step.Arguments)), $"the shell reads back the words of {step.Program}");
                foreach (var value in new[] { step.Folder, step.Output }.Concat(step.Environment?.Select(variable => variable.Value) ?? []).Concat(step.Checks?.SelectMany(check => new[] { check.Path, check.Sha256 }) ?? []).OfType<string>())
                    Assert.That(ProofShellWords.Split(ProofCertificateCommand.Quoted(value)), Is.EqualTo(new[] { value }), $"{step.Program}: {value}");
            }
        });
    }

    [TestCase(ProofRunWords.EXPORT)]
    [TestCase(ProofRunWords.COMPILED)]
    public async Task NoStepNamesAPathOfTheMachineOrANodeTest(string form)
    {
        using var drive = new ProofReplayDrive();
        await drive.RunAsync(await drive.SubmitAsync(form));
        var recheck = (await ProofReplayRunTests.Certified(drive)).GetProperty("recheck");
        var text = recheck.GetRawText();
        var values = Steps(recheck.GetProperty("recipe")).SelectMany(step => new[] { step.Program, step.Folder, step.Output }
            .Concat(step.Arguments).Concat(step.Environment?.Select(variable => variable.Value) ?? []).Concat(step.Checks?.Select(check => check.Path) ?? [])).OfType<string>().ToList();

        Assert.Multiple(() =>
        {
            foreach (var value in values.Where(value => !value.StartsWith("https://", StringComparison.Ordinal) && !value.Contains('\n')))
                Assert.That(Path.IsPathRooted(value) || value.Contains(":\\", StringComparison.Ordinal) || value.StartsWith('~'), Is.False, $"'{value}' is a path of the machine");

            foreach (var machine in new[] { drive.Root, Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar), Environment.MachineName, Environment.UserName }.Where(word => word.Length > 2))
                Assert.That(text, Does.Not.Contain(machine).IgnoreCase.And.Not.Contain(machine.Replace('\\', '/')).IgnoreCase, "the run's machine");

            Assert.That(text, Does.Not.Contain("ticket").IgnoreCase.And.Not.Contain("node").IgnoreCase, "no ticket and no node");
        });
    }

    #endregion

    #region Tools

    /// <summary>The steps of a certificate's recipe, read as a reader reads them.</summary>
    internal static List<ProofCertificateRecipeStepData> Steps(JsonElement element)
    {
        var recipe = element.ValueKind == JsonValueKind.Array ? element : element.GetProperty("recheck").GetProperty("recipe");
        return [.. recipe.EnumerateArray().Select(ProofCertificateRecipeJson.Read)];
    }

    /// <summary>Each digest a step reads that no earlier step of its platform checked, by platform.</summary>
    private static List<string> Unchecked(List<ProofCertificateRecipeStepData> steps)
    {
        var found = new List<string>();
        foreach (var platform in ProofDocumentWords.PLATFORMS)
        {
            var checkedSoFar = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (step, index) in steps.Select((step, index) => (step, index)).Where(pair => pair.step.Platforms is not { Count: > 0 } platforms || platforms.Contains(platform)))
            {
                found.AddRange(step.Inputs.Where(input => !checkedSoFar.Contains(input)).Select(input => $"{platform}: step {index} ({step.Program}) reads {input[..8]} before any step checked it"));
                checkedSoFar.UnionWith(step.Checks?.Select(check => check.Sha256) ?? []);
            }
        }

        return found;
    }

    /// <summary>The digest the recipe holds a file to: the same on every platform, or null when no step checks it.</summary>
    private static string? Checked(List<ProofCertificateRecipeStepData> steps, string path)
    {
        var digests = steps.SelectMany(step => step.Checks ?? []).Where(check => check.Path == path).Select(check => check.Sha256).Distinct().ToList();
        return digests.Count == 1 ? digests[0] : null;
    }

    private static string Variables(ProofCertificateRecipeStepData step)
    {
        return string.Join(' ', (step.Environment ?? []).Select(variable => $"{variable.Name}={variable.Value}"));
    }

    private static string Text(JsonElement element, string name)
    {
        return element.GetProperty(name).GetString()!;
    }

    private static string ProofProfileSampleDigest(int place)
    {
        return ProofProfileSample.Digest([(byte)place]);
    }

    /// <summary>Every toolchain the certificate names fetched, checked and unpacked on its own platform.</summary>
    private static void Toolchains(JsonElement certificate, List<ProofCertificateRecipeStepData> steps)
    {
        foreach (var toolchain in certificate.GetProperty("recheck").GetProperty("toolchains").EnumerateArray())
        {
            var platform = Text(toolchain, "platform");
            var url = Text(toolchain, "url");
            var file = url[(url.LastIndexOf('/') + 1)..];
            var fetched = steps.Single(step => step.Program == "curl" && step.Arguments.Contains(url));
            var check = steps.Single(step => step.Checks?.Any(item => item.Path == file) == true);
            var unpacked = steps.Single(step => step.Program == "tar" && step.Arguments.Contains(file));

            Assert.That(fetched.Platforms, Is.EqualTo(new[] { platform }), url);
            Assert.That((check.Platforms, check.Checks![0].Sha256, check.Program), Is.EqualTo((new List<string> { platform }, Text(toolchain, "sha256"), platform == "osx-arm64" ? "shasum" : "sha256sum")));
            Assert.That((unpacked.Platforms, unpacked.Inputs, unpacked.Arguments.Skip(3)), Is.EqualTo((new List<string> { platform }, new List<string> { Text(toolchain, "sha256") }, new[] { "-C", $"lean-{Text(toolchain, "lean")}", "--strip-components=1" })));
            Assert.That(steps.IndexOf(fetched), Is.LessThan(steps.IndexOf(check)).And.LessThan(steps.IndexOf(unpacked)));
        }
    }

    /// <summary>Mathlib at the certificate's revision in a repository of its own, its cache by the revision's lake.</summary>
    private static void Mathlib(JsonElement certificate, List<ProofCertificateRecipeStepData> steps)
    {
        var git = steps.Where(step => step.Program == "git").Select(step => string.Join(' ', step.Arguments)).ToList();
        Assert.That(git, Is.EqualTo(new[]
        {
            "init -q mathlib4",
            "-C mathlib4 fetch -q --depth 1 https://github.com/leanprover-community/mathlib4 " + Text(certificate.GetProperty("versions"), "mathlib"),
            "-C mathlib4 checkout -q FETCH_HEAD"
        }));

        var cache = steps.Single(step => step.Arguments.SequenceEqual(["exe", "cache", "get"]));
        Assert.That((cache.Program, cache.Version, cache.Folder), Is.EqualTo(("../lean-4.36.0/bin/lake", "4.36.0", "mathlib4")));
    }

    /// <summary>The configurations written as the verifications ran, then the comparator (Lake's sandbox on Linux) and nanoda of the pinned toolchain.</summary>
    private static void Kernels(JsonElement certificate, List<ProofCertificateRecipeStepData> steps)
    {
        var export = Text(certificate.GetProperty("inputs").GetProperty("export"), "sha256");
        var challenge = Text(certificate.GetProperty("claim").GetProperty("challenge"), "export_sha256");
        var comparators = steps.Where(step => step.Verification == ProofResultWords.COMPARE).ToList();
        var nanoda = steps.Single(step => step.Verification == ProofResultWords.KERNEL);
        var configuration = steps.Single(step => step.Output == "comparator.json").Arguments[1];

        Assert.That(comparators.Select(step => (string.Join(',', step.Platforms!), step.Arguments.Last())), Is.EqualTo(new[]
        {
            ("linux-x64", "solution.ndjson"), ("win-x64,osx-arm64", "--inadvisably-no-sandbox")
        }), "Lake's own sandbox on Linux, none elsewhere");
        Assert.That(comparators.Select(step => (step.Program, step.Version)).Distinct(), Is.EqualTo(new[] { ("lean-4.36.0/bin/lake", "4.36.0") }), "the pinned toolchain's lake");
        Assert.That(comparators[0].Inputs, Is.EqualTo(new[] { challenge, export }));
        Assert.That((nanoda.Program, nanoda.Version, nanoda.Arguments, nanoda.Inputs, nanoda.Threads), Is.EqualTo(("lean-4.36.0/bin/nanoda_bin", "0.4.17", new List<string> { "nanoda_config.json" }, new List<string> { export }, 4)));
        Assert.That(configuration, Does.Contain("\"theorem_names\":[\"sum_true\"]").And.Contain("\"enable_nanoda\":false"));
        Assert.That(steps.Single(step => step.Output == "nanoda_config.json").Arguments[1], Does.Contain("\"export_file_path\":\"solution.ndjson\""));
    }

    #endregion
}
