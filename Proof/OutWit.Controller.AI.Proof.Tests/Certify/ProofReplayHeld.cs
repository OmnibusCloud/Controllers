using System.Text.Json;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Tests.Documents;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// A replay's four documents held as a lab holds them: each to its schema (the tests' own reading of it, which names
/// the members it refuses), and all of them to each other by the validator a lab runs.
/// </summary>
internal static class ProofReplayHeld
{
    #region Functions

    /// <summary>Holds a replay's documents.</summary>
    /// <param name="documents">The documents by their words: certificate, report, integrity, provenance.</param>
    /// <returns>The certificate.</returns>
    public static JsonElement Hold(IReadOnlyDictionary<string, JsonElement> documents)
    {
        Assert.Multiple(() =>
        {
            foreach (var (word, document) in documents)
            {
                var root = ProofDocumentRun.Parse(File.ReadAllText(SchemaPath(document)));
                var schema = new ProofSchemaCheck(root);
                Assert.That(schema.IsValid(document), Is.True, $"the {word} is of its schema; what is not: {string.Join(", ", Invalid(schema, root, root, document, word))}");
            }

            var violations = ProofDocumentsValidator.ReplayRun(documents[ProofReplayCertify.CERTIFICATE], documents[ProofReplayCertify.REPORT], documents[ProofReplayCertify.INTEGRITY],
                documents[ProofReplayCertify.PROVENANCE]);
            Assert.That(violations.Select(violation => violation.Detail), Is.Empty, "the documents hold together");
        });

        return documents[ProofReplayCertify.CERTIFICATE];
    }

    /// <summary>A certificate's outcome, assurance and reasons, in one line.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>The line.</returns>
    public static string Words(JsonElement certificate)
    {
        var reasons = certificate.GetProperty("assurance_reasons").EnumerateArray().Select(reason => reason.GetString());
        return string.Join(' ', new[] { certificate.GetProperty("outcome").GetString(), certificate.GetProperty("assurance").GetString() }.Concat(reasons));
    }

    /// <summary>The members of a document that their part of the schema refuses, down to the deepest: what a failure names.</summary>
    /// <param name="check">The schema's check.</param>
    /// <param name="root">The schema, whose definitions a reference names.</param>
    /// <param name="schema">The part of it the value is held to.</param>
    /// <param name="value">The value.</param>
    /// <param name="path">The value's place, for the words.</param>
    /// <returns>The places refused, each with its value.</returns>
    public static IEnumerable<string> Invalid(ProofSchemaCheck check, JsonElement root, JsonElement schema, JsonElement value, string path)
    {
        var resolved = schema;
        while (resolved.ValueKind == JsonValueKind.Object && resolved.TryGetProperty("$ref", out var reference))
            resolved = root.GetProperty("$defs").GetProperty(reference.GetString()![(reference.GetString()!.LastIndexOf('/') + 1)..]);

        if (value.ValueKind == JsonValueKind.Object && resolved.ValueKind == JsonValueKind.Object && resolved.TryGetProperty("properties", out var properties))
        {
            var deeper = value.EnumerateObject().Where(member => properties.TryGetProperty(member.Name, out var part) && !check.IsValid(part, member.Value))
                .SelectMany(member => Invalid(check, root, properties.GetProperty(member.Name), member.Value, $"{path}.{member.Name}")).ToList();
            if (deeper.Count > 0)
                return deeper;
        }

        if (value.ValueKind == JsonValueKind.Array && resolved.ValueKind == JsonValueKind.Object && resolved.TryGetProperty("items", out var items))
        {
            var deeper = value.EnumerateArray().Select((item, place) => (item, place)).Where(pair => !check.IsValid(items, pair.item))
                .SelectMany(pair => Invalid(check, root, items, pair.item, $"{path}[{pair.place}]")).ToList();
            if (deeper.Count > 0)
                return deeper;
        }

        return [$"{path}: {value}"];
    }

    #endregion

    #region Tools

    private static string SchemaPath(JsonElement document)
    {
        var file = ProofDocumentRun.OUTPUTS[document.GetProperty("schema").GetString()!];
        return Path.Combine(ProofTestPaths.SolutionRoot(), ProofDocumentRun.CONTROLLER_DOCS, file);
    }

    #endregion
}
