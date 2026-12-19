using System.Globalization;
using OutWit.Controller.AI.Vision.Live.Documents;

namespace OutWit.Controller.AI.Vision.Live.Commands;

/// <summary>
/// The folder a run's products go to (<c>preview</c>, <c>dataset</c>, <c>fetch</c>) or a preflight is saved in. It is
/// made, and held to be writable and free of another run's documents, before anything is sent: a folder that cannot be
/// written is found before the fleet has done the work, and a folder that holds an earlier run's documents is refused
/// rather than mixed (<c>check</c> would read the two runs as one).
/// </summary>
internal static class VisionLiveFolder
{
    #region Constants

    private const string WRITE_CHECK = ".vision-live-write-check";

    private const string FETCH_PREFIX = "vision-fetch-";

    private const int FOLDER_ID_CHARACTERS = 12;

    #endregion

    #region Functions

    /// <summary>
    /// Makes a run's folder and holds it to be writable and free.
    /// </summary>
    /// <param name="folder">The folder; made when it is not there.</param>
    /// <param name="problem">Why it cannot be used; null when it can.</param>
    /// <returns>True when it can be used.</returns>
    public static bool Prepare(string folder, out string? problem)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var held = VisionLiveDocuments.ALL.Select(document => document.File).Append(VisionLiveDocuments.RUN_FILE).Append(VisionLiveDocuments.PREFLIGHT_FILE)
                .Where(file => File.Exists(Path.Combine(folder, file))).ToList();
            if (held.Count > 0)
            {
                problem = $"the folder {folder} already holds {string.Join(", ", held)}, of another run: name another --out, or empty it";
                return false;
            }

            var check = Path.Combine(folder, WRITE_CHECK);
            File.WriteAllBytes(check, []);
            File.Delete(check);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            problem = $"the folder {folder} cannot be written: {exception.GetType().Name}";
            return false;
        }

        problem = null;
        return true;
    }

    /// <summary>
    /// Removes a run's folder that got nothing (a job that failed, a stop before any document): no empty folder is left
    /// behind.
    /// </summary>
    /// <param name="folder">The folder.</param>
    public static void RemoveIfEmpty(string folder)
    {
        try
        {
            if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                Directory.Delete(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // an empty folder of the tool's own; nothing is lost when it stays
        }
    }

    /// <summary>The folder a run's products go to when none is named: the prefix and the time now.</summary>
    /// <param name="prefix"><c>vision-preview-</c>, <c>vision-dataset-</c> or <c>vision-preflight-</c>.</param>
    /// <returns>The folder, in the current folder.</returns>
    public static string DefaultFolder(string prefix)
    {
        return prefix + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
    }

    /// <summary>The folder a fetched run's products go to when none is named: <c>vision-fetch-</c> and the head of the job's id.</summary>
    /// <param name="id">The job.</param>
    /// <returns>The folder, in the current folder.</returns>
    public static string FetchFolder(Guid id)
    {
        return FETCH_PREFIX + id.ToString("N")[..FOLDER_ID_CHARACTERS];
    }

    #endregion
}
