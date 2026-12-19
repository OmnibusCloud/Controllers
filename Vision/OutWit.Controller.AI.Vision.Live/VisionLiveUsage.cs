using OutWit.Controller.AI.Vision.Model;
using static OutWit.Controller.AI.Vision.Live.VisionLiveArguments;
using static OutWit.Controller.AI.Vision.Live.VisionLiveRunOptions;

namespace OutWit.Controller.AI.Vision.Live;

/// <summary>The tool's usage text.</summary>
internal static class VisionLiveUsage
{
    #region Functions

    /// <summary>
    /// Writes the usage.
    /// </summary>
    /// <param name="output">Where it goes.</param>
    public static void Write(TextWriter output)
    {
        output.WriteLine("vision-live preflight <template.blend> <manifest.json> [run options] [--out <folder>] [--names <file>]");
        output.WriteLine("vision-live preview   <template.blend> <manifest.json> [--first N] [--last N] [--resolution WxH] [--samples N] [--denoise] [fetch options]");
        output.WriteLine("vision-live dataset   <template.blend> <manifest.json> --first N --last N [run options] [fetch options]");
        output.WriteLine("vision-live fetch     <job id> [fetch options]");
        output.WriteLine("vision-live check     <folder> [--expected EXPECTED.json --run <name>] [--manifest <manifest.json>] [--template <template.blend>] [--python <python>] [--sample N] [--names <file>]");
        output.WriteLine("vision-live leaks     <folder> --names <file>");
        output.WriteLine();
        output.WriteLine("run options, by the names of the options document (absent: the controller's default):");
        output.WriteLine($"  {FIRST} N, {LAST} N           firstFrame, lastFrame (a preview: the first {VisionOptionsRules.PREVIEW_FRAMES} frames from {FIRST}, 1 when absent)");
        output.WriteLine($"  {RESOLUTION} WxH            resolutionX, resolutionY (absent: the scene's)");
        output.WriteLine($"  {SAMPLES} N                samples (absent: the scene's; at most {VisionOptionsRules.MAX_SAMPLES})");
        output.WriteLine($"  {DENOISE}                  denoise (a flag)");
        output.WriteLine($"  {RATE} R                   samplingRate, {VisionOptionsRules.MIN_SAMPLING_RATE}..{VisionOptionsRules.MAX_SAMPLING_RATE} (absent: {VisionOptionsRules.DEFAULT_SAMPLING_RATE})");
        output.WriteLine($"  {BATCH} N                  batchSize, {VisionOptionsRules.MIN_BATCH_SIZE}..{VisionOptionsRules.MAX_BATCH_SIZE} (absent: {VisionOptionsRules.MAX_BATCH_SIZE} from {VisionOptionsRules.LARGE_RUN_FRAMES} frames, else {VisionOptionsRules.MIN_BATCH_SIZE})");
        output.WriteLine("fetch options:");
        output.WriteLine($"  {OUT} <folder>             a folder of the tool's own, made when it is not there; one that holds another run's documents is refused");
        output.WriteLine($"  {IMAGES} all|sample|none     which shards' archives are downloaded (absent: all)");
        output.WriteLine($"  {SAMPLE} N                 how many shards' images are checked whole, the others by their headers (absent: {DEFAULT_SAMPLE})");
        output.WriteLine($"  {PYTHON} <python>          a Python with pycocotools: every COCO file is loaded in it");
        output.WriteLine($"  {NAMES} <file>             the fleet's machine names, user names and node ids, one a line: no line, document or archive may hold them");
        output.WriteLine();
        output.WriteLine("environment (preflight, preview, dataset, fetch):");
        output.WriteLine($"  {VisionLiveEnvironment.SERVER_VARIABLE}    the server's URL");
        output.WriteLine($"  {VisionLiveEnvironment.IDENTITY_VARIABLE}  the identity server's URL");
        output.WriteLine($"  {VisionLiveEnvironment.KEY_VARIABLE}       a wit_sk_ application key");
        output.WriteLine($"  {VisionLiveEnvironment.WHERE_THE_KEY_GOES}");
        output.WriteLine();
        output.WriteLine("Ctrl+C stops the work (a job goes on on the server, and the tool says how to fetch it); a second Ctrl+C ends the tool at once");
        output.WriteLine();
        output.WriteLine($"exit: {VisionLiveExitCodes.OK} done, and everything held; " +
                         $"{VisionLiveExitCodes.FAILED} a job, a document, a COCO file, an archive or a preflight failed; " +
                         $"{VisionLiveExitCodes.USAGE} the command line, an input, the folder or the environment is wrong (nothing was sent); " +
                         $"{VisionLiveExitCodes.ALARM} a run reports something a lab must look at, or a document, an archive or a line names a machine, a node, a path or a time; " +
                         $"{VisionLiveExitCodes.DIFFER} the folder differs from the kit (check --expected); " +
                         $"{VisionLiveExitCodes.STOPPED} stopped by Ctrl+C; " +
                         $"{VisionLiveExitCodes.ERROR} the connection, the server or this machine failed (what is left on the server is said)");
    }

    #endregion
}
