// The consumer of the Vision packages, which the build server builds against the packages it packed (the workflow
// "AI Vision", its consumer step); it is not compiled into the tests. Its build staged the module (vision.module) and
// the scripts (@Scripts) from the packages, and nothing of the controller lies beside the program. It loads the module
// with the engine's own plugin loader, beside the Variables, Grid and Render modules the build staged, as a server
// does (one load context), compiles the three scripts, runs Vision.Capabilities, and says where each assembly came
// from: Vision from the module the packages staged, Render's model from Render's module.
//
//     VisionConsumer <modules folder> <scripts folder> <blobs folder>

using Microsoft.Extensions.DependencyInjection;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

if (args.Length != 3)
{
    Console.Error.WriteLine("VisionConsumer MODULES SCRIPTS BLOBS");
    return 64;
}

var (modules, scripts, folder) = (args[0], args[1], args[2]);
var engine = WitEngineSdk.Instance;
engine.Reload(useIsolatedContext: false, logger: null, moduleFolder: modules, configureServices: services => services.AddSingleton<IWitBlobService>(new ConsumerBlobs(folder)));

foreach (var script in Directory.GetFiles(scripts, "*.wit").Order(StringComparer.Ordinal))
{
    engine.Compile(File.ReadAllText(script));
    Console.WriteLine("compiled: " + Path.GetFileName(script));
}

var job = engine.Compile("Job:VisionCapabilitiesOf() { Blob:capabilities = Vision.Capabilities(); }");
var status = await engine.ScheduleAndWaitAsync(job);
Console.WriteLine("capabilities: " + status.Result + (job.Variables["capabilities"].Value is Guid id ? " " + File.ReadAllText(Path.Combine(folder, id.ToString("N"))) : ""));

foreach (var name in new[] { "OutWit.Controller.AI.Vision", "OutWit.Controller.AI.Vision.Model", "OutWit.Controller.Render", "OutWit.Controller.Render.Model" })
{
    var loaded = AppDomain.CurrentDomain.GetAssemblies().Where(assembly => assembly.GetName().Name == name).ToList();
    Console.WriteLine($"assembly: {name} {loaded.Count} {string.Join(' ', loaded.Select(assembly => assembly.Location))}");
}

return status.Result == WitProcessingResult.Completed ? 0 : 1;

/// <summary>The consumer's blobs: a folder, each blob a file named by its id.</summary>
internal sealed class ConsumerBlobs : IWitBlobService
{
    private readonly string m_folder;

    public ConsumerBlobs(string folder)
    {
        m_folder = folder;
        Directory.CreateDirectory(folder);
    }

    public Task<string> GetLocalPathAsync(Guid blobId)
    {
        return Task.FromResult(Path.Combine(m_folder, blobId.ToString("N")));
    }

    public Task<Guid> UploadFileAsync(string localFilePath)
    {
        var id = Guid.NewGuid();
        File.Copy(localFilePath, Path.Combine(m_folder, id.ToString("N")));
        return Task.FromResult(id);
    }

    public Task<Guid> UploadBytesAsync(byte[] data, string fileName)
    {
        var id = Guid.NewGuid();
        File.WriteAllBytes(Path.Combine(m_folder, id.ToString("N")), data);
        return Task.FromResult(id);
    }
}
