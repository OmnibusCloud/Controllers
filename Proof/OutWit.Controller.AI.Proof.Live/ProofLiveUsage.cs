using OutWit.Controller.AI.Proof.Live.Commands;
using OutWit.Controller.AI.Proof.Model;
using static OutWit.Controller.AI.Proof.Live.ProofLiveArgumentsOptions;

namespace OutWit.Controller.AI.Proof.Live;

/// <summary>The tool's usage text.</summary>
internal static class ProofLiveUsage
{
    #region Functions

    /// <summary>
    /// Writes the usage.
    /// </summary>
    /// <param name="output">Where it goes.</param>
    public static void Write(TextWriter output)
    {
        output.WriteLine("proof-live diagnostics [--out <folder>]");
        output.WriteLine("proof-live prepare [--profile <id>]");
        output.WriteLine("proof-live preflight <items.jsonl> [check options] [--out <folder>]");
        output.WriteLine("proof-live run       <items.jsonl> [check options] [--out <folder>]");
        output.WriteLine("proof-live replay-preflight <manifest.json> <challenge.json> <project> [replay options] [--out <folder>]");
        output.WriteLine("proof-live replay    <manifest.json> <challenge.json> <project> [replay options] [--out <folder>]");
        output.WriteLine("proof-live fetch     <job id> [--out <folder>]");
        output.WriteLine("proof-live expect    <folder> <EXPECTED.json>");
        output.WriteLine();
        output.WriteLine("check options, by the names of the options document (absent: the default; 0 is the default too, but for the two rates, where it is none):");
        output.WriteLine($"  {PROFILE} <id>            profile         the check profile (absent: {ProofCheckOptionsRules.DEFAULT_PROFILE})");
        output.WriteLine($"  {MAX_HEARTBEATS} N      max_heartbeats  Lean's budget of an item (absent: {ProofCheckOptionsRules.DEFAULT_MAX_HEARTBEATS}; at most {ProofCheckOptionsRules.MAX_HEARTBEATS})");
        output.WriteLine($"  {HARD_CAP} S             hard_cap_s      the wall cap of an item (absent: {ProofCheckOptionsRules.DEFAULT_HARD_CAP_SECONDS}; at most {ProofCheckOptionsRules.MAX_HARD_CAP_SECONDS})");
        output.WriteLine($"  {AXIOMS} a,b,c|{NO_AXIOMS}   permitted_axioms (absent: {string.Join(",", ProofAxioms.STANDARD)})");
        output.WriteLine($"  {ProofLiveArguments.ALLOW_NATIVE}           allow_native    accept native-evaluation axioms (a flag)");
        output.WriteLine($"  {CONFIRM} {ProofLiveOptions.Words<ProofConfirm>()}      confirm         (absent: all)");
        output.WriteLine($"  {CONFIRM_RATE} R          confirm_rate    with sample, 0 to 1 (absent: {ProofCheckOptionsRules.DEFAULT_CONFIRM_RATE})");
        output.WriteLine($"  {RECHECK_RATE} R          recheck_rate    0 to 1 (absent: {ProofCheckOptionsRules.DEFAULT_RECHECK_RATE})");
        output.WriteLine("replay options:");
        output.WriteLine($"  {STAGES} {ProofLiveOptions.Words<ProofStages>()}    stages          (absent: full; the export form takes full only)");
        output.WriteLine($"  {AXIOMS} a,b,c|{NO_AXIOMS}   permitted_axioms (absent: {string.Join(",", ProofAxioms.STANDARD)})");
        output.WriteLine($"  {ProofLiveArguments.ALLOW_NATIVE}           allow_native    (a replay refuses it)");
        output.WriteLine($"  {MEMORY_CAP} MB           memory_cap_mb   (absent: from the export's size; at most {ProofReplayOptionsRules.MAX_MEMORY_CAP_MB})");
        output.WriteLine($"  {WALL_CAP} MIN            wall_cap_min    (absent: from the export's size; at most {ProofReplayOptionsRules.MAX_WALL_CAP_MINUTES})");
        output.WriteLine();
        output.WriteLine("--out: a folder of the tool's own, made when it is not there; one that holds the documents of a run is refused");
        output.WriteLine();
        output.WriteLine("environment (every verb but expect):");
        output.WriteLine($"  {ProofLiveEnvironment.SERVER_VARIABLE}    the server's URL");
        output.WriteLine($"  {ProofLiveEnvironment.IDENTITY_VARIABLE}  the identity server's URL");
        output.WriteLine($"  {ProofLiveEnvironment.KEY_VARIABLE}      a wit_sk_ application key");
        output.WriteLine($"  {ProofLiveEnvironment.WHERE_THE_KEY_GOES}");
        output.WriteLine($"  {ProofLiveEnvironment.NAMES_VARIABLE}     (every verb, may be unset) the fleet's machine names and node ids, parted by commas:");
        output.WriteLine("                            no document and no printed line may hold them, nor this machine's name, a GUID or a path");
        output.WriteLine();
        output.WriteLine("Ctrl+C stops the work (a job goes on on the server, and the tool says how to fetch it); a second Ctrl+C ends the tool at once");
        output.WriteLine();
        output.WriteLine($"exit: {ProofLiveExitCodes.OK} done, and everything held; " +
                         $"{ProofLiveExitCodes.FAILED} a job, a document or a preflight failed; " +
                         $"{ProofLiveExitCodes.USAGE} the command line, an input, the folder or the environment is wrong (nothing was sent); " +
                         $"{ProofLiveExitCodes.ALARM} a run reports something a lab must look at, or a document or a line names a machine, a node or a path; " +
                         $"{ProofLiveExitCodes.DIFFER} the folder differs from the kit (expect); " +
                         $"{ProofLiveExitCodes.STOPPED} stopped by Ctrl+C; " +
                         $"{ProofLiveExitCodes.ERROR} the connection, the server or this machine failed (what is left on the server is said)");
    }

    #endregion
}
