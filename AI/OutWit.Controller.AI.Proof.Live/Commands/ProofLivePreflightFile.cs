using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace OutWit.Controller.AI.Proof.Live.Commands;

/// <summary>
/// A preflight saved beside nothing else in a folder (<c>preflight.json</c>), so that
/// <c>expect</c> can hold it to a kit: the preflight as its job document carries it (members in
/// camel case, words for the enums), under the name of its kind.
/// </summary>
internal static class ProofLivePreflightFile
{
    #region Constants

    /// <summary>The form of the file.</summary>
    public const string SCHEMA = "proof-live-preflight/1";

    /// <summary>The kind of a check run's preflight.</summary>
    public const string CHECK = "check";

    /// <summary>The kind of a replay's preflight.</summary>
    public const string REPLAY = "replay";

    private static readonly JsonSerializerOptions OPTIONS = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true
    };

    #endregion

    #region Functions

    /// <summary>
    /// Writes a preflight into a folder.
    /// </summary>
    /// <typeparam name="T">The preflight's type.</typeparam>
    /// <param name="folder">The folder, held free by <see cref="ProofLiveFolder.Prepare"/>.</param>
    /// <param name="kind"><see cref="CHECK"/> or <see cref="REPLAY"/>.</param>
    /// <param name="preflight">The preflight.</param>
    /// <returns>The file's name.</returns>
    public static string Write<T>(string folder, string kind, T preflight)
    {
        var file = new JsonObject
        {
            ["schema"] = SCHEMA,
            ["kind"] = kind,
            ["value"] = JsonSerializer.SerializeToNode(preflight, OPTIONS)
        };

        File.WriteAllText(Path.Combine(folder, ProofLiveFolder.PREFLIGHT_FILE), file.ToJsonString(OPTIONS));
        return ProofLiveFolder.PREFLIGHT_FILE;
    }

    #endregion
}
