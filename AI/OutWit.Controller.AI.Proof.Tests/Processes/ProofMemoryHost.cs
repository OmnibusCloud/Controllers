using System.Globalization;
using System.Runtime.InteropServices;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// A program that holds memory for a while, for the tests of the process runner: it takes the memory from
/// the system at once, writes to each of its pages, waits and ends; or it takes it a little at a time
/// until it has it all or the system gives no more, and then waits.
/// <code>
/// dotnet OutWit.Controller.AI.Proof.Tests.dll hold MEBIBYTES SECONDS
/// dotnet OutWit.Controller.AI.Proof.Tests.dll grow MEBIBYTES SECONDS STEP_MEBIBYTES
/// </code>
/// The growing program writes on standard error, after each step, the bytes the system has given it so far.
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

    /// <summary>Takes the memory a step at a time, writing to each page, until it has it all or the system refuses a step; then waits.</summary>
    /// <param name="arguments">The arguments, the program's name first.</param>
    /// <returns>0: it was all held; 1: the system refused a step.</returns>
    public static async Task<int> GrowAsync(string[] arguments)
    {
        var mebibytes = int.Parse(arguments[1], CultureInfo.InvariantCulture);
        var seconds = int.Parse(arguments[2], CultureInfo.InvariantCulture);
        var stepBytes = int.Parse(arguments[3], CultureInfo.InvariantCulture) * MEBIBYTE;
        var held = new List<nint>();
        var refused = false;
        for (var taken = 0L; taken < mebibytes * MEBIBYTE && !refused; taken += stepBytes)
        {
            try
            {
                var step = Marshal.AllocHGlobal((nint)stepBytes);
                for (var at = 0L; at < stepBytes; at += PAGE_BYTES)
                    Marshal.WriteByte(step + (nint)at, 1);

                held.Add(step);
                Console.Error.WriteLine((taken + stepBytes).ToString(CultureInfo.InvariantCulture));
                Console.Error.Flush();
            }
            catch (OutOfMemoryException)
            {
                refused = true;
            }
        }

        await Task.Delay(TimeSpan.FromSeconds(seconds)).ConfigureAwait(false);
        foreach (var step in held)
            Marshal.FreeHGlobal(step);

        return refused ? 1 : 0;
    }

    #endregion
}
