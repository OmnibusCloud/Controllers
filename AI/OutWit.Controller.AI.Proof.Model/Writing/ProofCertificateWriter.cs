using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// Writes the certificate of a <c>replay</c> (<c>proof-certificate/1</c>,
/// <c>docs/proof-certificate.schema.json</c>): one document a lab can publish. It writes a
/// certificate only when the certificate is what its settled state makes of it
/// (<see cref="ProofCertificateDocument.Settle"/>): every word, count and fixed sentence of the
/// settlement, every member the presence rules leave out written null, and a verification for every
/// step of the full stage that ran. Anything else is refused before a byte is written. The members
/// are written in the contract's order; a time has at most three decimals; a message is held by
/// <see cref="ProofDocumentText"/>. It names no machine and no platform of a copy.
/// </summary>
public static class ProofCertificateWriter
{
    #region Constants

    private const int MAX_DIFFERENCES = 8;

    #endregion

    #region Functions

    /// <summary>Writes the certificate.</summary>
    /// <param name="stream">Where.</param>
    /// <param name="certificate">The certificate, as <see cref="ProofCertificateDocument.Settle"/> made it.</param>
    /// <param name="state">The settled state of its steps.</param>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    /// <exception cref="ProofDocumentException">The certificate is not what its state makes of it: nothing was written.</exception>
    public static void Write(Stream stream, ProofCertificateData certificate, ProofCertificateStateData state)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(state);

        var problems = Problems(certificate, state);
        if (problems.Count > 0)
            throw new ProofDocumentException(problems);

        using var writer = new Utf8JsonWriter(stream, ProofJsonOut.OPTIONS);
        WriteDocument(writer, certificate);
    }

    /// <summary>What keeps a certificate from being written for a state: none when it is what the state makes of it.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="state">The settled state of its steps.</param>
    /// <returns>One sentence a problem.</returns>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    public static IReadOnlyList<string> Problems(ProofCertificateData certificate, ProofCertificateStateData state)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(state);

        var problems = new List<string>();
        if (state.Stages != ProofRunWords.FAST)
        {
            foreach (var step in new[] { state.Compare, state.Kernel }.OfType<ProofStepData>())
            {
                if (certificate.Stages.Full.Verifications.All(verification => verification.Verification != step.Step))
                    problems.Add($"stages.full.verifications has no '{step.Step}', a step that ran");

                if (certificate.Dimensions.KernelVerification.Kernels.All(kernel => kernel.Verification != step.Step))
                    problems.Add($"dimensions.kernel_verification.kernels has no '{step.Step}', a step that ran");
            }
        }

        var settled = ProofCertificateDocument.Settle(certificate, state);
        if (!settled.Is(certificate))
            problems.AddRange(Differences(certificate, settled).Select(path => $"{path} is not what the certificate's state makes of it"));

        return problems;
    }

    #endregion

    #region Tools

    private static void WriteDocument(Utf8JsonWriter writer, ProofCertificateData certificate)
    {
        writer.WriteStartObject();
        writer.WriteString("schema", ProofDocumentWords.CERTIFICATE);
        writer.WriteString("outcome", certificate.Outcome);
        writer.WriteString("execution", certificate.Execution);
        writer.WriteString("assurance", certificate.Assurance);
        ProofJsonOut.Texts(writer, "assurance_reasons", certificate.AssuranceReasons);
        WriteRefusal(writer, certificate.Refusal);
        WriteClaim(writer, certificate.Claim);
        WriteDimensions(writer, certificate.Dimensions);
        ProofCertificateParts.WriteInputs(writer, certificate.Inputs);
        ProofCertificateParts.WriteVersions(writer, certificate.Versions);
        ProofCertificateParts.WriteStages(writer, certificate.Stages);
        ProofCertificateParts.WriteRecheck(writer, certificate.Recheck);
        ProofJsonOut.Texts(writer, "messages", certificate.Messages);
        writer.WriteEndObject();
    }

    private static void WriteRefusal(Utf8JsonWriter writer, ProofCertificateRefusalData? refusal)
    {
        if (refusal is null)
        {
            writer.WriteNull("refusal");
            return;
        }

        writer.WriteStartObject("refusal");
        writer.WriteString("code", refusal.Code);
        writer.WriteString("where", refusal.Where);
        ProofJsonOut.Message(writer, "message", refusal.Message);
        writer.WriteEndObject();
    }

    private static void WriteClaim(Utf8JsonWriter writer, ProofCertificateClaimData claim)
    {
        writer.WriteStartObject("claim");
        writer.WriteStartArray("theorems");
        foreach (var theorem in claim.Theorems)
        {
            writer.WriteStartObject();
            writer.WriteString("name", theorem.Name);
            ProofJsonOut.TextsOrNull(writer, "axioms", theorem.Axioms);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();

        var challenge = claim.Challenge;
        writer.WriteStartObject("challenge");
        writer.WriteString("source", challenge.Source);
        ProofCertificateParts.WriteCatalogue(writer, challenge.Catalogue);
        writer.WriteStartArray("modules");
        foreach (var module in challenge.Modules)
        {
            writer.WriteStartObject();
            writer.WriteString("name", module.Name);
            writer.WriteString("sha256", module.Sha256);
            writer.WriteString("text", module.Text);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        ProofCertificateParts.WriteOptions(writer, challenge.Options);
        ProofJsonOut.Number(writer, "thread_stack_kb", challenge.ThreadStackKb);
        writer.WriteString("sha256", challenge.Sha256);
        ProofJsonOut.Text(writer, "export_sha256", challenge.ExportSha256);
        ProofJsonOut.Number(writer, "export_bytes", challenge.ExportBytes);
        writer.WriteEndObject();

        ProofJsonOut.Texts(writer, "permitted_axioms", claim.PermittedAxioms);
        writer.WriteBoolean("allow_native", claim.AllowNative);
        writer.WriteEndObject();
    }

    private static void WriteDimensions(Utf8JsonWriter writer, ProofCertificateDimensionsData dimensions)
    {
        writer.WriteStartObject("dimensions");

        var statement = dimensions.StatementIntegrity;
        writer.WriteStartObject("statement_integrity");
        writer.WriteString("result", statement.Result);
        writer.WriteString("matcher", statement.Matcher);
        writer.WriteString("matcher_version", statement.MatcherVersion);
        writer.WriteNumber("independent_matchers", statement.IndependentMatchers);
        ProofJsonOut.Text(writer, "checked_by", statement.CheckedBy);
        writer.WriteEndObject();

        var axioms = dimensions.AxiomIntegrity;
        writer.WriteStartObject("axiom_integrity");
        writer.WriteString("result", axioms.Result);
        ProofJsonOut.TextsOrNull(writer, "used", axioms.Used);
        ProofJsonOut.Number(writer, "native", axioms.Native);
        writer.WriteEndObject();

        var kernels = dimensions.KernelVerification;
        writer.WriteStartObject("kernel_verification");
        writer.WriteString("result", kernels.Result);
        writer.WriteString("scope", kernels.Scope);
        writer.WriteStartArray("kernels");
        foreach (var kernel in kernels.Kernels)
        {
            writer.WriteStartObject();
            writer.WriteString("name", kernel.Name);
            writer.WriteString("version", kernel.Version);
            writer.WriteString("verification", kernel.Verification);
            writer.WriteString("outcome", kernel.Outcome);
            writer.WriteNumber("machines_agreed", kernel.MachinesAgreed);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();

        var execution = dimensions.ExecutionIntegrity;
        writer.WriteStartObject("execution_integrity");
        writer.WriteString("result", execution.Result);
        writer.WriteString("binding", execution.Binding);
        writer.WriteNumber("disputes", execution.Disputes);
        writer.WriteNumber("lies", execution.Lies);
        writer.WriteEndObject();

        var source = dimensions.SourceProvenance;
        writer.WriteStartObject("source_provenance");
        writer.WriteString("result", source.Result);
        ProofCertificateParts.WriteProject(writer, source.Project);
        ProofJsonOut.Text(writer, "sources_sha256", source.SourcesSha256);
        writer.WriteEndObject();

        writer.WriteEndObject();
    }

    /// <summary>The paths at which two certificates' documents differ: the first few, in the document's order.</summary>
    private static List<string> Differences(ProofCertificateData certificate, ProofCertificateData settled)
    {
        using var left = JsonDocument.Parse(Bytes(certificate));
        using var right = JsonDocument.Parse(Bytes(settled));
        var differences = new List<string>();

        // A walk of two trees side by side, with a stack of its own.
        var pending = new Stack<(string Path, JsonElement Left, JsonElement Right)>();
        pending.Push(("", left.RootElement, right.RootElement));
        while (pending.Count > 0 && differences.Count < MAX_DIFFERENCES)
        {
            var (path, a, b) = pending.Pop();
            if (a.ValueKind == JsonValueKind.Object && b.ValueKind == JsonValueKind.Object)
            {
                var names = a.EnumerateObject().Select(property => property.Name).Union(b.EnumerateObject().Select(property => property.Name), StringComparer.Ordinal).Reverse();
                foreach (var name in names)
                {
                    var child = path.Length == 0 ? name : $"{path}.{name}";
                    if (!a.TryGetProperty(name, out var x) || !b.TryGetProperty(name, out var y))
                        differences.Add(child);
                    else
                        pending.Push((child, x, y));
                }
            }
            else if (a.ValueKind == JsonValueKind.Array && b.ValueKind == JsonValueKind.Array && a.GetArrayLength() == b.GetArrayLength())
            {
                for (var index = a.GetArrayLength() - 1; index >= 0; index--)
                    pending.Push(($"{path}[{index}]", a[index], b[index]));
            }
            else if (a.GetRawText() != b.GetRawText())
            {
                differences.Add(path);
            }
        }

        return differences.Count > 0 ? differences : ["the certificate"];
    }

    private static byte[] Bytes(ProofCertificateData certificate)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, ProofJsonOut.OPTIONS))
            WriteDocument(writer, certificate);

        return stream.ToArray();
    }

    #endregion
}
