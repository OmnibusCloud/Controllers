using System.Text;
using System.Text.Json;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What a part of the store is: written beside the part's files when they are whole, as the last
/// thing before the part is moved into its place. A folder without a record that can be read whole
/// is no part.
/// </summary>
internal sealed class ProofProfileRecord
{
    #region Constants

    /// <summary>The record's file in a part's folder.</summary>
    public const string FILE = "record.json";

    private const string SCHEMA = "proof-store/1";
    private const int MOST_BYTES = 4096;

    private static readonly JsonSerializerOptions OPTIONS = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, WriteIndented = true };

    #endregion

    #region Functions

    /// <summary>
    /// Writes the record into a part's folder, down to the disk.
    /// </summary>
    /// <param name="folder">The part's folder.</param>
    /// <exception cref="IOException">The record could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder may not be written.</exception>
    public void Write(string folder)
    {
        using var file = new FileStream(Path.Combine(folder, FILE), FileMode.Create, FileAccess.Write, FileShare.None);
        file.Write(JsonSerializer.SerializeToUtf8Bytes(this, OPTIONS));
        file.Flush(flushToDisk: true);
    }

    /// <summary>
    /// Reads the record of a part's folder.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The record; null when there is none that can be read whole.</returns>
    public static ProofProfileRecord? Read(string folder)
    {
        try
        {
            var file = new FileInfo(Path.Combine(folder, FILE));
            if (!file.Exists || file.Length > MOST_BYTES)
                return null;

            var record = JsonSerializer.Deserialize<ProofProfileRecord>(File.ReadAllText(file.FullName, Encoding.UTF8), OPTIONS);
            return record is { Schema: SCHEMA, Id: not null, Key: not null, ListSha256: not null } && Enum.IsDefined(record.Kind) ? record : null;
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception) || exception is JsonException)
        {
            return null;
        }
    }

    #endregion

    #region Properties

    /// <summary>The record's form.</summary>
    public string Schema { get; init; } = SCHEMA;

    /// <summary>Which part of a profile it is.</summary>
    public required ProofProfilePartKind Kind { get; init; }

    /// <summary>A label for people: a Lean version, a profile's id.</summary>
    public required string Id { get; init; }

    /// <summary>What the part is, exactly: the SHA-256 of its list when that is pinned, else of what it was made from.</summary>
    public required string Key { get; init; }

    /// <summary>The SHA-256 of the list of its files.</summary>
    public required string ListSha256 { get; init; }

    #endregion
}
