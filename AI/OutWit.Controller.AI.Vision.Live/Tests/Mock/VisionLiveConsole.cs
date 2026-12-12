using OutWit.Controller.AI.Vision.Live.Server;

namespace OutWit.Controller.AI.Vision.Live.Tests.Mock;

/// <summary>The tool run as the console runs it, its lines kept: a command line, an environment, a server in memory.</summary>
internal static class VisionLiveConsole
{
    #region Constants

    /// <summary>The machine name the tests run as: looked for in every line, document and archive.</summary>
    public const string MACHINE = "TEST-RIG-07";

    #endregion

    #region Functions

    /// <summary>
    /// Runs a command line.
    /// </summary>
    /// <param name="args">The command line.</param>
    /// <param name="server">The server the verbs that connect are given; null when none may connect.</param>
    /// <param name="variables">The environment; none when null.</param>
    /// <returns>The exit code and every line the tool printed.</returns>
    public static async Task<(int Code, string Output)> RunAsync(IReadOnlyList<string> args, IVisionLiveServer? server = null, IReadOnlyDictionary<string, string>? variables = null)
    {
        using var output = new StringWriter();
        var environment = variables ?? new Dictionary<string, string>
        {
            [VisionLiveEnvironment.SERVER_VARIABLE] = "https://server.example",
            [VisionLiveEnvironment.IDENTITY_VARIABLE] = "https://identity.example",
            [VisionLiveEnvironment.KEY_VARIABLE] = "wit_sk_test"
        };
        var code = await Program.RunAsync(args, output, MACHINE, name => environment.GetValueOrDefault(name),
            (_, _, _) => server != null ? Task.FromResult(server) : throw new InvalidOperationException("the test gives no server"), CancellationToken.None);
        TestContext.Out.WriteLine(output.ToString());
        return (code, output.ToString());
    }

    #endregion
}
