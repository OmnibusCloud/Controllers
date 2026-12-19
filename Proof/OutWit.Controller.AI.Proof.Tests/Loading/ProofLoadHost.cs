using System.Reflection;
using System.Runtime.Loader;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.AI.Proof.Tests.Loading;

/// <summary>
/// A host that loads the controller's module as a client does, in a process that holds nothing of the
/// controller: by the engine's plugin loader, in a context of the module's own, from the module's folder.
/// It lists the activities, runs one of them, and packs and unpacks a file with the module's own copy of
/// zstd; a host whose engine knows a cache storage has one, and the controller must ask it.
/// <code>
/// dotnet OutWit.Controller.AI.Proof.Tests.dll load MODULES FOLDER
/// </code>
/// It writes what it saw, a line each, and ends with 0. No type of the controller is named here: naming one
/// would load the copy beside the tests.
/// </summary>
internal static class ProofLoadHost
{
    #region Constants

    /// <summary>The line of the version of the host's engine interfaces.</summary>
    public const string ENGINE = "engine interfaces: ";

    /// <summary>The line of whether the engine knows a cache storage.</summary>
    public const string CACHE = "cache storage: ";

    /// <summary>The line of the activities the controller brought.</summary>
    public const string ACTIVITIES = "activities: ";

    /// <summary>The line of where the controller's assembly is.</summary>
    public const string ASSEMBLY = "assembly: ";

    /// <summary>The line of the folder the controller's store lies in.</summary>
    public const string STORE = "store: ";

    /// <summary>The line of what the diagnostics say.</summary>
    public const string DIAGNOSTICS = "diagnostics: ";

    /// <summary>The line of the file that was packed and unpacked.</summary>
    public const string PACKED = "packed: ";

    private const string CONTROLLER = "OutWit.Controller.AI.Proof";
    private const string INTERFACE = "OutWit.Engine.Interfaces.IWitCacheStorage";
    private const string SCRIPT = "Job:ProofDiagnostics() { ProofRuntimeDiagnostics:result = Proof.RuntimeDiagnostics(); }";

    #endregion

    #region Functions

    /// <summary>Runs the host.</summary>
    /// <param name="arguments">The arguments, the program's name first.</param>
    /// <returns>0: the module loaded and worked; 1: it did not; 64: the arguments were not understood.</returns>
    public static async Task<int> RunAsync(string[] arguments)
    {
        if (arguments.Length != 3)
        {
            Console.Error.WriteLine("load MODULES FOLDER");
            return 64;
        }

        var (modules, folder) = (arguments[1], arguments[2]);
        var known = typeof(IWitTempStorage).Assembly.GetType(INTERFACE);
        Console.WriteLine(ENGINE + typeof(IWitTempStorage).Assembly.GetName().Version);

        var services = new ServiceCollection();
        services.AddSingleton<IWitTempStorage>(new ProofTestTempStorage(Path.Combine(folder, "temp")));
        services.AddSingleton<IWitBlobService>(new ProofTestBlobService(Path.Combine(folder, "blobs")));
        if (known != null)
            services.AddSingleton(known, ProofLoadCacheStorage.Of(known, Path.Combine(folder, "cache")));

        var node = WitEngineNodeSdk.Instance;
        node.Reload(useIsolatedContext: true, logger: NullLogger.Instance, moduleFolder: modules, configureServices: all => Add(all, services));
        Console.WriteLine(ACTIVITIES + string.Join(' ', node.RegisteredActivities.Where(name => name.StartsWith("Proof.", StringComparison.Ordinal)).Order(StringComparer.Ordinal)));

        var engine = WitEngineSdk.Instance;
        engine.Reload(useIsolatedContext: true, logger: NullLogger.Instance, moduleFolder: modules, configureServices: all => Add(all, services));
        var job = engine.Compile(SCRIPT);
        var status = await engine.ScheduleAndWaitAsync(job);
        Console.WriteLine(DIAGNOSTICS + status.Result + " " + status.Message + job.Variables["result"].Value);

        // The node and the host each loaded it, by a loader of its own.
        var assemblies = AssemblyLoadContext.All.SelectMany(context => context.Assemblies).Where(assembly => assembly.GetName().Name == CONTROLLER).ToList();
        foreach (var assembly in assemblies)
            Console.WriteLine($"{ASSEMBLY}{(AssemblyLoadContext.GetLoadContext(assembly) == AssemblyLoadContext.Default ? "the host's own context" : "a context of its own")} {assembly.Location}");

        var controller = assemblies[0];
        Console.WriteLine(STORE + Store(controller, services.BuildServiceProvider()));
        Console.WriteLine(PACKED + Pack(controller, folder));
        Console.WriteLine(CACHE + (known == null ? "the engine knows none" : "asked by " + string.Join(", ", ProofLoadCacheStorage.Asked.Distinct())));
        return status.Result == WitProcessingResult.Completed ? 0 : 1;
    }

    #endregion

    #region Tools

    private static void Add(IServiceCollection all, IServiceCollection services)
    {
        foreach (var service in services)
            all.Add(service);
    }

    /// <summary>The folder of the store a node of this host has.</summary>
    private static string Store(Assembly controller, IServiceProvider services)
    {
        var type = controller.GetType(CONTROLLER + ".Node.ProofNode", throwOnError: true)!;
        var node = type.GetMethod("Of", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, [services, NullLogger.Instance])!;
        var store = type.GetProperty("Store")!.GetValue(node)!;
        return (string)store.GetType().GetProperty("Folder")!.GetValue(store)!;
    }

    /// <summary>A file packed and unpacked by the module, which needs its copy of zstd for it.</summary>
    private static string Pack(Assembly controller, string folder)
    {
        var type = controller.GetType(CONTROLLER + ".Delivery.ProofExportPacking", throwOnError: true)!;
        var (source, packed, unpacked) = (Path.Combine(folder, "source"), Path.Combine(folder, "packed"), Path.Combine(folder, "unpacked"));
        File.WriteAllText(source, string.Concat(Enumerable.Repeat("a line of an export\n", 10_000)));
        type.GetMethod("Pack")!.Invoke(null, [source, packed, CancellationToken.None]);
        type.GetMethod("Unpack")!.Invoke(null, [packed, unpacked, new FileInfo(source).Length, CancellationToken.None]);
        var zstd = AssemblyLoadContext.All.SelectMany(context => context.Assemblies).Where(assembly => assembly.GetName().Name == "ZstdSharp").Select(assembly => assembly.Location);
        return $"{File.ReadAllBytes(source).AsSpan().SequenceEqual(File.ReadAllBytes(unpacked))} {new FileInfo(packed).Length < new FileInfo(source).Length / 10} {string.Join(' ', zstd)}";
    }

    #endregion
}
