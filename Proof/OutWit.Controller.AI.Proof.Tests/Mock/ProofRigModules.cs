using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The controller modules a test rig loads: a named set, laid out in a folder of the rig's own, each
/// checked to be what this build made. Every controller of the repository stages its module into one
/// folder (<c>@Controllers/&lt;configuration&gt;</c> at the solution root); a rig that loaded that folder
/// would load whatever lay there, a module of another controller or one an earlier build left. A module
/// whose assembly is not byte for byte the one this build produced is a failure that names it.
/// </summary>
internal static class ProofRigModules
{
    #region Constants

    /// <summary>The Proof controller's module.</summary>
    public const string PROOF = "proof.module";

    /// <summary>The module Proof depends on.</summary>
    public const string VARIABLES = "variables.module";

    /// <summary>The module of Grid.ForEach.</summary>
    public const string GRID = "grid.module";

    /// <summary>What a package needs to go through the engine to in-process nodes, and nothing else.</summary>
    public static readonly IReadOnlyList<string> ENGINE = [PROOF, VARIABLES, GRID];

    /// <summary>What a host needs to load the Proof controller alone.</summary>
    public static readonly IReadOnlyList<string> CONTROLLER = [PROOF, VARIABLES];

    private const string MANIFEST = "controller.json";
    private const string ASSEMBLY_NAME = "assemblyName";
    private const string RIG_FOLDER = "@Rig";
    private const string STAGED_FOLDER = "@Controllers";

    private static readonly IReadOnlyDictionary<string, string> PROJECTS = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [PROOF] = Path.Combine("Proof", "OutWit.Controller.AI.Proof"),
        [VARIABLES] = Path.Combine("Variables", "OutWit.Controller.Variables"),
        [GRID] = Path.Combine("Grid", "OutWit.Controller.Grid")
    };

    #endregion

    #region Fields

    private static readonly ConcurrentDictionary<string, string> STAGED = new(StringComparer.Ordinal);

    #endregion

    #region Functions

    /// <summary>
    /// Lays out a folder of the rig's own under the test output with exactly the named modules of this
    /// build: once a process, which keeps hold of the assemblies it loads. Ignores the test locally when
    /// the build staged them not; fails it on the build server.
    /// </summary>
    /// <param name="name">The folder's name; a folder of that name from an earlier process is replaced.</param>
    /// <param name="modules">The modules to load.</param>
    /// <param name="proof">
    /// The folder the Proof module is taken from instead of the one this build staged: the module a project that took the
    /// packages had staged by their targets. Its assembly too must be byte for byte the one this build produced.
    /// </param>
    /// <returns>The folder.</returns>
    public static string Stage(string name, IReadOnlyList<string> modules, string? proof = null)
    {
        if (STAGED.TryGetValue(name, out var known))
            return known;

        var root = ProofTestPaths.SolutionRoot();
        var staged = Path.Combine(root, STAGED_FOLDER, Configuration);
        var sources = modules.ToDictionary(module => module, module => module == PROOF && proof != null ? proof : Path.Combine(staged, module), StringComparer.Ordinal);
        if (proof != null)
            Assert.That(File.Exists(Path.Combine(proof, MANIFEST)), Is.True, $"the module named to be loaded has its {MANIFEST}");

        if (modules.Any(module => !File.Exists(Path.Combine(sources[module], MANIFEST))))
        {
            var message = $"The build staged no {string.Join(", ", modules)}.";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(message);

            Assert.Ignore(message);
        }

        foreach (var module in modules)
            Assert.That(Problem(sources[module], module, root), Is.Empty);

        var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, RIG_FOLDER, name);
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);

        foreach (var module in modules)
            Copy(sources[module], Path.Combine(folder, module));

        return STAGED[name] = folder;
    }

    /// <summary>The name of the assembly a module's manifest says is the controller's.</summary>
    /// <param name="folder">The module's folder.</param>
    /// <returns>The name; empty when the manifest has none.</returns>
    public static string AssemblyOf(string folder)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, MANIFEST)));
        return document.RootElement.TryGetProperty(ASSEMBLY_NAME, out var name) ? name.GetString() ?? "" : "";
    }

    #endregion

    #region Tools

    /// <summary>Why a staged module is not the one of this build; empty when it is.</summary>
    private static string Problem(string folder, string module, string root)
    {
        var output = TestContext.CurrentContext.TestDirectory;
        var file = AssemblyOf(folder) + ".dll";
        var assembly = Path.Combine(folder, file);
        if (!File.Exists(assembly))
            return $"{module} holds no {file}";

        var framework = Path.GetFileName(output.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var references = new List<string> { Path.Combine(root, PROJECTS[module], "bin", Configuration, framework, file) };
        if (module == PROOF)
            references.Add(Path.Combine(output, file));

        return references.All(reference => File.Exists(reference) && Sha256(reference) == Sha256(assembly))
            ? ""
            : $"the staged {module} is not what this build made of its project: build the test project again";
    }

    private static void Copy(string source, string destination)
    {
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    private static string Sha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    #endregion

    #region Properties

    /// <summary>The configuration this test assembly was built with (Release on the build server).</summary>
    private static string Configuration => typeof(ProofRigModules).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "Debug";

    #endregion
}
