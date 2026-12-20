using System.Globalization;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// A client that is quit while a program of the controller's runs: it starts one that would go on for a minute, says the
/// program's number, and ends itself without a word to it, as a client's process does.
/// <code>
/// dotnet OutWit.Controller.AI.Proof.Tests.dll quit
/// </code>
/// </summary>
internal static class ProofQuitHost
{
    #region Constants

    /// <summary>How long the program would run.</summary>
    public const int SECONDS = 60;

    #endregion

    #region Functions

    /// <summary>Starts the program and ends.</summary>
    /// <returns>Never: the process ends by its own call.</returns>
    public static Task<int> RunAsync()
    {
        var tree = ProofProcessTree.Start(ProofProcessPrograms.Shell($"ping -n {SECONDS} 127.0.0.1 > nul", $"sleep {SECONDS}", TimeSpan.FromMinutes(2)));
        Console.Out.WriteLine(tree.Id.ToString(CultureInfo.InvariantCulture));
        Console.Out.Flush();
        Environment.Exit(0);
        return Task.FromResult(1);
    }

    #endregion
}
