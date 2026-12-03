using OutWit.Controller.AI.Proof.Tests.Loading;
using OutWit.Controller.AI.Proof.Tests.Processes;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests;

/// <summary>
/// The test assembly run as a program, for what a test must see in a process of its own:
/// <c>prepare</c>, a preparation of a profile (<see cref="ProofProfileHost"/>), <c>load</c>, a host that
/// loads the controller's module (<see cref="ProofLoadHost"/>), and <c>hold</c>, a program that holds memory
/// (<see cref="ProofMemoryHost"/>). This class names no type of the controller, so that it is not loaded before
/// the second one's plugin loader loads it.
/// </summary>
internal static class ProofTestProgram
{
    #region Constants

    /// <summary>The program that holds memory.</summary>
    public const string HOLD = "hold";

    #endregion

    #region Functions

    /// <summary>The program's entry.</summary>
    /// <param name="arguments">The arguments: which program, and its own.</param>
    /// <returns>0: it did what it was asked for; 64: the arguments were not understood.</returns>
    public static Task<int> Main(string[] arguments)
    {
        return arguments.FirstOrDefault() switch
        {
            "prepare" => ProofProfileHost.RunAsync(arguments),
            "load" => ProofLoadHost.RunAsync(arguments),
            HOLD => ProofMemoryHost.RunAsync(arguments),
            _ => Unknown()
        };
    }

    private static Task<int> Unknown()
    {
        Console.Error.WriteLine("prepare ... | load ... | hold ...");
        return Task.FromResult(64);
    }

    #endregion
}
