using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Manifest;

namespace OutWit.Controller.AI.Proof.Tests.Compiled;

/// <summary>
/// The files a manifest's modules name: each module's files at its module's path, and a manifest whose modules cannot
/// be such files on every platform refused in words.
/// </summary>
[TestFixture]
public sealed class ProofCompiledFilesTests
{
    #region Constants

    private const string DIGEST = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    #endregion

    #region Files Tests

    [Test]
    public void TheModulesFilesAreAtTheirPathsTest()
    {
        var files = ProofCompiledFiles.Of(
        [
            new ProofReplayManifestModuleData { Module = "Pro", Olean = DIGEST },
            new ProofReplayManifestModuleData { Module = "Pro.Basic.Main", Olean = DIGEST, OleanServer = DIGEST, OleanPrivate = DIGEST, Ir = DIGEST }
        ], out var problem);

        Assert.Multiple(() =>
        {
            Assert.That(problem, Is.Null);
            Assert.That(files!.Paths, Is.EquivalentTo(new[]
            {
                "Pro.olean", "Pro/Basic/Main.olean", "Pro/Basic/Main.olean.server", "Pro/Basic/Main.olean.private", "Pro/Basic/Main.ir"
            }));
            Assert.That(files.Modules, Is.EqualTo(new[] { "Pro", "Pro.Basic.Main" }));
        });
    }

    [TestCase("a module without its .olean")]
    [TestCase("a module whose name has an empty part")]
    [TestCase("a module of the name of a device")]
    [TestCase("a module of a character no file name has")]
    [TestCase("a module twice")]
    [TestCase("two modules but for the case of their letters")]
    [TestCase("a digest that is none")]
    [TestCase("no module")]
    [TestCase("more modules than a compiled form has")]
    public void AManifestsModulesThatAreNoFilesAreRefusedTest(string broken)
    {
        var modules = new List<ProofReplayManifestModuleData> { new() { Module = "Pro.Main", Olean = DIGEST } };
        switch (broken)
        {
            case "a module without its .olean":
                modules.Add(new ProofReplayManifestModuleData { Module = "Pro.Other", Ir = DIGEST });
                break;
            case "a module whose name has an empty part":
                modules.Add(new ProofReplayManifestModuleData { Module = "Pro..Other", Olean = DIGEST });
                break;
            case "a module of the name of a device":
                modules.Add(new ProofReplayManifestModuleData { Module = "Pro.Aux", Olean = DIGEST });
                break;
            case "a module of a character no file name has":
                modules.Add(new ProofReplayManifestModuleData { Module = "Pro.A:B", Olean = DIGEST });
                break;
            case "a module twice":
                modules.Add(new ProofReplayManifestModuleData { Module = "Pro.Main", Olean = DIGEST });
                break;
            case "two modules but for the case of their letters":
                modules.Add(new ProofReplayManifestModuleData { Module = "Pro.main", Olean = DIGEST });
                break;
            case "a digest that is none":
                modules[0].Ir = "not a digest";
                break;
            case "no module":
                modules.Clear();
                break;
            case "more modules than a compiled form has":
                modules = [.. Enumerable.Range(0, ProofInputLimits.COMPILED_MODULES + 1).Select(index => new ProofReplayManifestModuleData { Module = "M" + index, Olean = DIGEST })];
                break;
        }

        var files = ProofCompiledFiles.Of(modules, out var problem);

        Assert.Multiple(() =>
        {
            Assert.That(files, Is.Null);
            Assert.That(problem, Is.Not.Null.And.Not.Empty);
            Assert.That(problem!.Length, Is.LessThan(ProofCompiledRefusal.NAME_SHOWN + 150), "a refusal names no more of the manifest than a name");
        });
    }

    [Test]
    public void AsManyModulesAsACompiledFormHasAreTakenTest()
    {
        var modules = Enumerable.Range(0, ProofInputLimits.COMPILED_MODULES).Select(index => new ProofReplayManifestModuleData { Module = "M" + index, Olean = DIGEST }).ToList();

        Assert.That(ProofCompiledFiles.Of(modules, out _)?.Paths, Has.Count.EqualTo(ProofInputLimits.COMPILED_MODULES));
    }

    #endregion
}
