using System.Diagnostics;
using System.Text;

namespace OutWit.Controller.AI.Verify.Tests.Build;

/// <summary>
/// A controller project of its own in the temp folder, made by the repository's shared build
/// files (<c>Build/OutWit.Controller.*</c>), whose <c>ControllerInstallByDefault</c> is set
/// from the command line or left out. <see cref="Run"/> runs the target that writes the
/// controller's manifest (<c>GenerateControllerBuildArtifacts</c>, which every build of a
/// controller runs before it compiles) and nothing else, so no restore and no compile are
/// needed and a case takes seconds. It is outside the repository: nothing it writes reaches
/// the repository's own modules.
/// </summary>
internal sealed class ControllerInstallByDefaultProbe : IDisposable
{
    #region Constants

    private const string CONTROLLER = "OutWit.Controller.DefaultProbe";
    private const string TARGET = "GenerateControllerBuildArtifacts";
    private const string MANIFEST = "controller.json";
    private const int RUN_TIMEOUT_MS = 300_000;

    // What a build started by "dotnet test" hands its children and a nested build must not take.
    private static readonly string[] INHERITED = ["MSBuildSDKsPath", "MSBUILD_EXE_PATH", "MSBuildExtensionsPath", "MSBuildLoadMicrosoftTargetsReadOnly", "MSBUILDUSESERVER"];

    #endregion

    #region Fields

    private readonly string m_root;
    private readonly string m_project;

    #endregion

    #region Constructors

    public ControllerInstallByDefaultProbe(string repositoryRoot)
    {
        m_root = Path.Combine(Path.GetTempPath(), "wit-install-default-" + Guid.NewGuid().ToString("N")[..8]);
        m_project = Path.Combine(m_root, "DefaultProbe", CONTROLLER);

        var build = Path.Combine(repositoryRoot, "Build");

        Write(Path.Combine(m_root, "OutWit.slnx"), "<Solution />\n");

        // The value comes from the command line; without "ProbeDeclares=true" the project
        // does not have the property at all, as every controller written before it.
        Write(Path.Combine(m_project, CONTROLLER + ".csproj"),
            $"""
             <Project Sdk="Microsoft.NET.Sdk">
               <Import Project="{Path.Combine(build, "OutWit.Controller.props")}" />
               <PropertyGroup>
                 <ControllerName>DefaultProbe</ControllerName>
                 <Version>1.0.0</Version>
                 <Description>A controller of the build's own tests that says whether nodes install it by default.</Description>
                 <PackageTags>test</PackageTags>
                 <ControllerInstallByDefault Condition="'$(ProbeDeclares)' == 'true'">$(ProbeInstallByDefault)</ControllerInstallByDefault>
               </PropertyGroup>
               <Import Project="{Path.Combine(build, "OutWit.Controller.targets")}" />
             </Project>
             """);
    }

    #endregion

    #region Functions

    /// <summary>Writes the controller's manifest with <c>ControllerInstallByDefault</c> as given.</summary>
    /// <param name="installByDefault">The property's value; <see langword="null"/> leaves the property out of the project.</param>
    /// <returns>The exit code of the build and its output.</returns>
    public (int ExitCode, string Output) Run(string? installByDefault)
    {
        // The last manifest must not be read for this one.
        if (File.Exists(Manifest))
            File.Delete(Manifest);

        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet")
        {
            WorkingDirectory = m_root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var argument in new[] { "msbuild", Path.Combine(m_project, CONTROLLER + ".csproj"), "-t:" + TARGET, "-nologo", "-v:minimal", "-nr:false" })
            start.ArgumentList.Add(argument);

        if (installByDefault != null)
        {
            start.ArgumentList.Add("-p:ProbeDeclares=true");
            start.ArgumentList.Add("-p:ProbeInstallByDefault=" + installByDefault);
        }

        foreach (var name in INHERITED)
            start.Environment.Remove(name);

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(RUN_TIMEOUT_MS))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail($"the probe's build did not end in {RUN_TIMEOUT_MS / 1000} s");
        }

        return (process.ExitCode, output.Result + errors.Result);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(m_root, recursive: true);
        }
        catch (IOException)
        {
            // A file still held by a process that is ending: the temp folder is the system's to clear.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    #endregion

    #region Tools

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    #endregion

    #region Properties

    /// <summary>The manifest the target writes (under the project's <c>obj</c>).</summary>
    public string Manifest => Path.Combine(m_project, "obj", "Debug", "net10.0", MANIFEST);

    #endregion
}
