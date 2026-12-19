using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Challenge;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The reading of a <c>replay</c>'s challenge (<c>proof-challenge/1</c>, the trusted statement) on the host, within its
/// bound: the members its schema lists, each once and of its kind; the source, and a catalogue entry only for
/// <c>catalogue</c>; 1 to 16 modules, names unique, each text at most 64 KiB; 1 to 64 theorems, each a name once; the
/// options of the allow-list with values of their kind; a thread stack within its ceiling. The texts then go through
/// the challenge's rules (<see cref="ProofChallengeModules"/>), whose refusals are the sanitizer's.
/// </summary>
internal static class ProofReplayChallengeReader
{
    #region Constants

    /// <summary>The most bytes of a challenge: sixteen modules of 64 KiB, escaped, and the rest.</summary>
    public const int MAX_BYTES = 8 << 20;

    /// <summary>The sentence of a challenge that is no JSON object.</summary>
    public const string NOT_JSON = "The challenge is not one JSON object of proof-challenge/1 within 8 MiB.";

    private const int DEPTH = 8;

    private static readonly string[] MEMBERS = ["schema", "source", "catalogue", "modules", "theorems", "options", "thread_stack_kb"];

    private static readonly string[] CATALOGUE = ["id", "revision", "sha256"];

    private static readonly string[] MODULE = ["name", "text"];

    #endregion

    #region Functions

    /// <summary>
    /// Reads a challenge.
    /// </summary>
    /// <param name="bytes">The challenge's bytes, at most <see cref="MAX_BYTES"/>.</param>
    /// <param name="problems">Takes a fixed sentence for each rule of the document the challenge breaks.</param>
    /// <returns>The challenge, its modules' digests and its own made; null when it breaks a rule of the document.</returns>
    public static ProofChallengeData? Read(ReadOnlyMemory<byte> bytes, List<string> problems)
    {
        ArgumentNullException.ThrowIfNull(problems);

        using var document = bytes.Length <= MAX_BYTES ? ProofReplayJson.Parse(bytes, DEPTH) : null;
        if (document is null)
        {
            problems.Add(NOT_JSON);
            return null;
        }

        var json = new ProofReplayJson(problems);
        var members = json.Members(document.RootElement, "the challenge", MEMBERS);
        if (members is null)
            return null;

        json.Text(members, "schema", schema => schema == ProofDocumentWords.CHALLENGE, $"'schema' must be {ProofDocumentWords.CHALLENGE}");
        var challenge = new ProofChallengeData
        {
            Source = json.Text(members, "source", ProofRunWords.CHALLENGE_SOURCES.Contains, "'source' must be job_owner, submitter or catalogue") ?? "",
            Theorems = json.Texts(members, "theorems", 1, 64, ProofReplayManifestReader.IsTheorem, "'theorems' must be 1 to 64 names, each once") ?? [],
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes.Span))
        };

        var catalogued = !ProofReplayJson.IsNull(members, "catalogue");
        if (challenge.Source == ProofRunWords.CATALOGUE && !catalogued)
            json.Add("A challenge from the catalogue names its entry in 'catalogue'");

        if (challenge.Source.Length > 0 && challenge.Source != ProofRunWords.CATALOGUE && catalogued)
            json.Add("'catalogue' is null unless the source is the catalogue");

        if (catalogued && json.Members(members["catalogue"], "'catalogue'", CATALOGUE) is { } entry)
        {
            challenge.Catalogue = new ProofChallengeCatalogueData
            {
                Id = json.Text(entry, "id", id => id.Length > 0, "'catalogue.id' must be a text") ?? "",
                Revision = json.Text(entry, "revision", ProofReplayManifestReader.IsCommit, "'catalogue.revision' must be a commit") ?? "",
                Sha256 = json.Text(entry, "sha256", ProofPackageCodec.IsDigest, "'catalogue.sha256' must be a SHA-256") ?? ""
            };
        }

        challenge.Modules = Modules(json, members) ?? [];
        challenge.Options = Options(json, members) ?? [];
        if (!ProofReplayJson.IsNull(members, "thread_stack_kb"))
            challenge.ThreadStackKb = json.Number(members, "thread_stack_kb", 1, ProofInputLimits.THREAD_STACK_KB, "'thread_stack_kb' must be from 1 to 1,048,576");

        return json.Holds ? challenge : null;
    }

    #endregion

    #region Tools

    private static List<ProofChallengeModuleData>? Modules(ProofReplayJson json, Dictionary<string, JsonElement> members)
    {
        if (!members.TryGetValue("modules", out var modules) || modules.ValueKind != JsonValueKind.Array || modules.GetArrayLength() is < 1 or > ProofInputLimits.CHALLENGE_MODULES)
        {
            json.Add("'modules' must be 1 to 16 modules");
            return null;
        }

        var read = new List<ProofChallengeModuleData>();
        foreach (var item in modules.EnumerateArray())
        {
            if (json.Members(item, "a module of 'modules'", MODULE) is not { } module)
                return null;

            var name = json.Text(module, "name", ProofCompiledRules.IsName, "a module of 'modules' has no module's name");
            var text = json.Text(module, "text", value => Encoding.UTF8.GetByteCount(value) <= ProofChallengeRules.MAX_MODULE_BYTES, "a module's 'text' must be a text of at most 64 KiB");
            if (name is null || text is null)
                return null;

            if (read.Any(earlier => earlier.Name == name))
            {
                json.Add("'modules' names a module twice");
                return null;
            }

            read.Add(new ProofChallengeModuleData { Name = name, Text = text, Sha256 = ProofChallengeModules.Digest(text) });
        }

        return read;
    }

    private static List<ProofChallengeOptionData>? Options(ProofReplayJson json, Dictionary<string, JsonElement> members)
    {
        if (ProofReplayJson.IsNull(members, "options"))
            return [];

        if (json.Members(members["options"], "'options'", ProofInputLimits.CHALLENGE_OPTIONS) is not { } options)
            return null;

        var read = new List<ProofChallengeOptionData>();
        foreach (var (name, value) in options)
        {
            var text = value.ValueKind switch
            {
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Number when value.TryGetInt64(out var number) && number >= 0 => number.ToString(CultureInfo.InvariantCulture),
                _ => null
            };

            if (text is null || !ProofChallengeRules.IsOption(name, text))
            {
                json.Add("an option of 'options' has no value of its kind: a flag, or a whole number of at most 10,000,000");
                return null;
            }

            read.Add(new ProofChallengeOptionData { Name = name, Value = text });
        }

        // The options in the allow-list's order: one challenge, one form of them.
        return [.. read.OrderBy(option => ProofInputLimits.CHALLENGE_OPTIONS.ToList().IndexOf(option.Name))];
    }

    #endregion
}
