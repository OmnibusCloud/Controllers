using System.Globalization;
using System.Runtime.InteropServices;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// A program that holds memory for a while, for the tests of the process runner: it takes the memory from
/// the system at once, writes to each of its pages, waits and ends.
/// <code>
/// dotnet OutWit.Controller.AI.Proof.Tests.dll hold MEBIBYTES SECONDS
/// </code>
/// </summary>
internal static class ProofMemoryHost
{
    #region Constants

    private const long MEBIBYTE = 1L << 20;

    private const int PAGE_BYTES = 4096;

    #endregion

    #region Functions

    /// <summary>Holds the memory.</summary>
    /// <param name="arguments">The arguments, the program's name first.</param>
    /// <returns>0: it was held; 1: the system did not give it.</returns>
    public static async Task<int> RunAsync(string[] arguments)
    {
        var bytes = int.Parse(arguments[1], CultureInfo.InvariantCulture) * MEBIBYTE;
        var seconds = int.Parse(arguments[2], CultureInfo.InvariantCulture);

        // Not an array: the runtime reads a Job Object's cap and would refuse one on its own.
        nint memory;
        try
        {
            memory = Marshal.AllocHGlobal((nint)bytes);
        }
        catch (OutOfMemoryException)
        {
            return 1;
        }

        for (var at = 0L; at < bytes; at += PAGE_BYTES)
            Marshal.WriteByte(memory + (nint)at, 1);

        await Task.Delay(TimeSpan.FromSeconds(seconds)).ConfigureAwait(false);
        Marshal.FreeHGlobal(memory);
        return 0;
    }

    #endregion
}
