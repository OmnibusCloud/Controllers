using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Loading;

/// <summary>
/// The controller's module in a host's process, as a node receives it: the folder the build staged, loaded by
/// the engine's plugin loader into a context of its own, in a program that has nothing of the controller
/// beside it. With the engine's interfaces of this repository, which know no cache storage, the store lies in
/// the host's temp storage; with those of an engine that has one, in the folder it gives the controller. The
/// same module loads in both. No module but the variables' is there: it is the scripts that need Grid.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofModuleLoadTests
{
    #region Constants

    /// <summary>The variable that names another build of the engine's interfaces, to load the module with that one too.</summary>
    private const string INTERFACES_VARIABLE = "PROOF_ENGINE_INTERFACES";

    private const string ACTIVITIES =
        "Proof.Begin Proof.Capabilities Proof.Certify Proof.ChallengeExport Proof.CheckBatch Proof.Collect Proof.Compare Proof.ConfirmBatch Proof.ExportCompiled Proof.Forget "
        + "Proof.Kernel Proof.MakeProfile Proof.Plan Proof.PlanPreparations Proof.PlanReplay Proof.Preflight Proof.PrepareProfile Proof.ReplayModules Proof.RuntimeDiagnostics "
        + "Proof.Settle Proof.SettleReplay Proof.Split Proof.Take Proof.Verify";
    private const string TESTS = "OutWit.Controller.AI.Proof.Tests.dll";
    private const string CONTROLLERS = "OutWit.Controller.";
    private const string ZSTD = "ZstdSharp.dll";
    private const string DEPENDENCIES = ".deps.json";

    #endregion

    #region Fields

    private readonly ProofProfileFolder m_folder = new();

    #endregion

    #region TearDown

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Load Tests

    [Test]
    public async Task AHostWhoseEngineKnowsNoCacheStorageLoadsTheModuleTest()
    {
        var said = await LoadAsync("without", null);

        Assert.Multiple(() =>
        {
            Assert.That(said[ProofLoadHost.ENGINE], Is.EqualTo("1.1.6.0"), "the version the repository's controllers are tested with");
            Assert.That(said[ProofLoadHost.CACHE], Is.EqualTo("the engine knows none"));
            Assert.That(said[ProofLoadHost.STORE], Is.EqualTo(Path.Combine(m_folder.In("without-work"), "temp", ProofProfileRootTemp.NAME)));
        });
    }

    [Test]
    public async Task AHostWhoseEngineHasACacheStorageLoadsItAndIsAskedTest()
    {
        var said = await LoadAsync("with", host => ProofEngineInterfaces.WithCacheStorage(Path.Combine(TestContext.CurrentContext.TestDirectory, ProofEngineInterfaces.FILE), host));

        Assert.That(said[ProofLoadHost.ENGINE], Is.EqualTo(ProofEngineInterfaces.VERSION));
        AssertCached(said, "with");
    }

    [Test]
    public async Task AHostWithTheNamedEngineInterfacesLoadsItTest()
    {
        var named = Environment.GetEnvironmentVariable(INTERFACES_VARIABLE);
        if (string.IsNullOrEmpty(named))
            Assert.Ignore($"No other build of the engine's interfaces is named ({INTERFACES_VARIABLE}).");

        var said = await LoadAsync("named", host => File.Copy(named!, host, overwrite: true));

        TestContext.Out.WriteLine(string.Join('\n', said.Select(line => line.Key + line.Value)));
        AssertCached(said, "named");
    }

    #endregion

    #region Tools

    private void AssertCached(Dictionary<string, string> said, string name)
    {
        Assert.Multiple(() =>
        {
            Assert.That(said[ProofLoadHost.CACHE], Is.EqualTo("asked by " + ControllerBuildInfo.NAME));
            Assert.That(said[ProofLoadHost.STORE], Is.EqualTo(Path.Combine(m_folder.In(name + "-work"), "cache", ControllerBuildInfo.NAME)));
        });
    }

    /// <summary>Loads the module in a process whose folder has the tests and the engine and nothing of the controller, and checks what every host must see.</summary>
    private async Task<Dictionary<string, string>> LoadAsync(string name, Action<string>? interfaces)
    {
        var modules = ProofRigModules.Stage("load", ProofRigModules.CONTROLLER);
        var host = Directory.CreateDirectory(m_folder.In(name)).FullName;
        foreach (var file in Directory.GetFiles(TestContext.CurrentContext.TestDirectory).Where(IsOfTheHost))
            File.Copy(file, Path.Combine(host, Path.GetFileName(file)));

        interfaces?.Invoke(Path.Combine(host, ProofEngineInterfaces.FILE));
        var work = Directory.CreateDirectory(m_folder.In(name + "-work")).FullName;

        using var process = ProofProfileHost.Start(Path.Combine(host, TESTS), ["load", modules, work]);
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.That(process.ExitCode, Is.Zero, await output + await errors);

        var said = (await output).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .GroupBy(line => line[..(line.IndexOf(": ", StringComparison.Ordinal) + 2)], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => string.Join('\n', group.Select(line => line[group.Key.Length..])), StringComparer.Ordinal);

        var module = Path.Combine(modules, ProofRigModules.PROOF);
        Assert.Multiple(() =>
        {
            Assert.That(said[ProofLoadHost.ACTIVITIES], Is.EqualTo(ACTIVITIES));
            Assert.That(said[ProofLoadHost.ASSEMBLY].Split('\n'), Has.All.StartsWith("a context of its own " + module).IgnoreCase);
            Assert.That(said[ProofLoadHost.DIAGNOSTICS], Does.StartWith("Completed").And.Contain(ControllerBuildInfo.VERSION));
            Assert.That(said[ProofLoadHost.PACKED], Does.StartWith("True True " + module).IgnoreCase, "packed and unpacked with the module's own copy of the library");
        });
        return said;
    }

    /// <summary>Whether a file beside the tests is one a host has: the engine and what it needs, and the program itself. The list of the program's dependencies names the controller, so the host goes without one.</summary>
    private static bool IsOfTheHost(string path)
    {
        var file = Path.GetFileName(path);
        return file == TESTS || !(file.StartsWith(CONTROLLERS, StringComparison.Ordinal) && file.EndsWith(".dll", StringComparison.Ordinal) || file == ZSTD || file.EndsWith(DEPENDENCIES, StringComparison.Ordinal));
    }

    #endregion
}
