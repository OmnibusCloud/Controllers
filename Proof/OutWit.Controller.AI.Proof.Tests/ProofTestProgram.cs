using OutWit.Controller.AI.Proof.Tests.Loading;
using OutWit.Controller.AI.Proof.Tests.Processes;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests;

/// <summary>
/// The test assembly run as a program, for what a test must see in a process of its own:
/// <c>prepare</c>, a preparation of a profile (<see cref="ProofProfileHost"/>), <c>load</c>, a host that
/// loads the controller's module (<see cref="ProofLoadHost"/>), <c>hold</c>, <c>grow</c> and <c>give-back</c>, programs that hold
/// memory (<see cref="ProofMemoryHost"/>), and <c>spawn</c>, a program that starts a child the moment it runs
/// (<see cref="ProofSpawnHost"/>), <c>quit</c>, a client that is quit while a program of the controller's runs
/// (<see cref="ProofQuitHost"/>), and <c>precheck</c>, the structural pre-check of a packed export in a process of
/// its own (<see cref="Replay.Real.ProofPrecheckHost"/>). This class names no type of the controller, so that it is not loaded before
/// the second one's plugin loader loads it.
/// </summary>
internal static class ProofTestProgram
{
    #region Constants

    /// <summary>The program that holds memory.</summary>
    public const string HOLD = "hold";

    /// <summary>The program that takes memory a little at a time until the system gives no more.</summary>
    public const string GROW = "grow";

    /// <summary>The program that gives memory back to macOS, which leaves it resident, and holds as much again.</summary>
    public const string GIVE_BACK = "give-back";

    /// <summary>The program that starts a child the moment it runs.</summary>
    public const string SPAWN = "spawn";

    /// <summary>The program that starts another by the controller's runner and quits while it runs.</summary>
    public const string QUIT = "quit";

    /// <summary>The program that runs the structural pre-check of a packed export.</summary>
    public const string PRECHECK = "precheck";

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
            GROW => ProofMemoryHost.GrowAsync(arguments),
            GIVE_BACK => ProofMemoryHost.GiveBackAsync(arguments),
            SPAWN => ProofSpawnHost.RunAsync(arguments),
            QUIT => ProofQuitHost.RunAsync(),
            PRECHECK => Replay.Real.ProofPrecheckHost.RunAsync(arguments),
            _ => Unknown()
        };
    }

    private static Task<int> Unknown()
    {
        Console.Error.WriteLine("prepare ... | load ... | hold ... | grow ... | give-back ... | spawn ... | quit | precheck ...");
        return Task.FromResult(64);
    }

    #endregion
}
