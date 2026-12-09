using System.Globalization;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Challenge;
using OutWit.Controller.AI.Proof.Model.Manifest;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// The parts of a certificate after its claim and dimensions, as <see cref="ProofCertificateWriter"/>
/// writes them: the inputs, the versions, the stages with their verifications, and how a reader
/// checks it alone; and the small objects the claim shares with them.
/// </summary>
internal static class ProofCertificateParts
{
    #region Functions

    /// <summary>Writes <c>inputs</c>.</summary>
    public static void WriteInputs(Utf8JsonWriter writer, ProofCertificateInputsData inputs)
    {
        writer.WriteStartObject("inputs");
        writer.WriteString("form", inputs.Form);
        writer.WriteString("manifest_sha256", inputs.ManifestSha256);

        var export = inputs.Export;
        if (export is null)
        {
            writer.WriteNull("export");
        }
        else
        {
            writer.WriteStartObject("export");
            writer.WriteString("blob_sha256", export.BlobSha256);
            writer.WriteNumber("blob_bytes", export.BlobBytes);
            writer.WriteString("compression", export.Compression);
            writer.WriteString("sha256", export.Sha256);
            writer.WriteNumber("bytes", export.Bytes);
            ProofJsonOut.Flag(writer, "verified", export.Verified);
            WriteMeta(writer, export.Meta);
            ProofJsonOut.Precheck(writer, "precheck", export.Precheck);
            WriteStatementCheck(writer, export.StatementCheck);
            writer.WriteEndObject();
        }

        var compiled = inputs.Compiled;
        if (compiled is null)
        {
            writer.WriteNull("compiled");
        }
        else
        {
            writer.WriteStartObject("compiled");
            writer.WriteString("blob_sha256", compiled.BlobSha256);
            writer.WriteNumber("blob_bytes", compiled.BlobBytes);
            writer.WriteNumber("modules", compiled.Modules);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
    }

    /// <summary>Writes <c>versions</c>.</summary>
    public static void WriteVersions(Utf8JsonWriter writer, ProofCertificateVersionsData versions)
    {
        writer.WriteStartObject("versions");
        writer.WriteString("lean", versions.Lean);
        writer.WriteString("mathlib", versions.Mathlib);

        var profile = versions.Profile;
        if (profile is null)
        {
            writer.WriteNull("profile");
        }
        else
        {
            writer.WriteStartObject("profile");
            writer.WriteString("id", profile.Id);
            writer.WriteString("manifest_sha256", profile.ManifestSha256);
            writer.WriteNumber("machines_agreed", profile.MachinesAgreed);
            writer.WriteBoolean("reproduced_from_source", profile.ReproducedFromSource);
            writer.WriteEndObject();
        }

        writer.WriteStartObject("toolchain");
        writer.WriteString("lean", versions.Toolchain.Lean);
        writer.WriteStartObject("archives");
        foreach (var platform in ProofDocumentWords.PLATFORMS)
        {
            var archive = versions.Toolchain.Archives.FirstOrDefault(archive => archive.Platform == platform);
            if (archive is not null)
                writer.WriteString(platform, archive.Sha256);
        }

        writer.WriteEndObject();
        writer.WriteEndObject();

        writer.WriteString("controller", versions.Controller);
        writer.WriteString("model", versions.Model);
        writer.WriteEndObject();
    }

    /// <summary>Writes <c>stages</c>: a stage that did not run is its state alone.</summary>
    public static void WriteStages(Utf8JsonWriter writer, ProofCertificateStagesData stages)
    {
        writer.WriteStartObject("stages");

        var fast = stages.Fast;
        writer.WriteStartObject("fast");
        writer.WriteString("state", fast.State);
        if (fast.State == ProofRunWords.RUN)
        {
            ProofJsonOut.Text(writer, "outcome", fast.Outcome);
            ProofJsonOut.Text(writer, "execution", fast.Execution);
            ProofJsonOut.Number(writer, "modules", fast.Modules);
            ProofJsonOut.Number(writer, "copies", fast.Copies);
            ProofJsonOut.Number(writer, "machines_agreed", fast.MachinesAgreed);
            ProofJsonOut.Text(writer, "settled_by", fast.SettledBy);
            ProofJsonOut.Seconds(writer, "seconds", fast.Seconds);
            ProofJsonOut.Text(writer, "trusted", fast.Trusted);
        }

        writer.WriteEndObject();

        var full = stages.Full;
        writer.WriteStartObject("full");
        writer.WriteString("state", full.State);
        if (full.State == ProofRunWords.RUN)
        {
            ProofJsonOut.Text(writer, "outcome", full.Outcome);
            writer.WriteStartArray("verifications");
            foreach (var verification in full.Verifications)
                WriteVerification(writer, verification);

            writer.WriteEndArray();
            ProofJsonOut.Number(writer, "declarations", full.Declarations);
            ProofJsonOut.Text(writer, "trusted", full.Trusted);
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    /// <summary>Writes <c>recheck</c>.</summary>
    public static void WriteRecheck(Utf8JsonWriter writer, ProofCertificateRecheckData recheck)
    {
        writer.WriteStartObject("recheck");

        var comparator = recheck.ComparatorConfig;
        writer.WriteStartObject("comparator_config");
        writer.WriteString("challenge_module", comparator.ChallengeModule);
        writer.WriteString("solution_module", comparator.SolutionModule);
        ProofJsonOut.Texts(writer, "theorem_names", comparator.TheoremNames);
        ProofJsonOut.Texts(writer, "permitted_axioms", comparator.PermittedAxioms);
        writer.WriteBoolean("enable_nanoda", comparator.EnableNanoda);
        writer.WriteEndObject();

        var nanoda = recheck.NanodaConfig;
        writer.WriteStartObject("nanoda_config");
        writer.WriteNumber("threads", nanoda.Threads);
        ProofJsonOut.Texts(writer, "extensions", nanoda.Extensions);
        ProofJsonOut.Texts(writer, "permitted_axioms", nanoda.PermittedAxioms);
        writer.WriteBoolean("allow_native", nanoda.AllowNative);
        writer.WriteEndObject();

        writer.WriteStartArray("toolchains");
        foreach (var toolchain in recheck.Toolchains)
        {
            writer.WriteStartObject();
            writer.WriteString("lean", toolchain.Lean);
            writer.WriteString("platform", toolchain.Platform);
            writer.WriteString("url", toolchain.Url);
            writer.WriteString("sha256", toolchain.Sha256);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        WriteRecipe(writer, recheck.Recipe);
        ProofJsonOut.Texts(writer, "commands", recheck.Commands);
        writer.WriteString("artifacts", recheck.Artifacts);
        writer.WriteString("warning", recheck.Warning);
        ProofJsonOut.Seconds(writer, "measured_seconds", recheck.MeasuredSeconds);
        writer.WriteEndObject();
    }

    /// <summary>Writes a challenge's catalogue entry, or null.</summary>
    public static void WriteCatalogue(Utf8JsonWriter writer, ProofChallengeCatalogueData? catalogue)
    {
        if (catalogue is null)
        {
            writer.WriteNull("catalogue");
            return;
        }

        writer.WriteStartObject("catalogue");
        writer.WriteString("id", catalogue.Id);
        writer.WriteString("revision", catalogue.Revision);
        writer.WriteString("sha256", catalogue.Sha256);
        writer.WriteEndObject();
    }

    /// <summary>
    /// Writes a challenge's Lean options as an object of their names: <c>true</c> and <c>false</c> as
    /// flags, a whole number as a number, anything else as the text Lean reads.
    /// </summary>
    public static void WriteOptions(Utf8JsonWriter writer, IEnumerable<ProofChallengeOptionData> options)
    {
        writer.WriteStartObject("options");
        foreach (var option in options)
        {
            if (option.Value is "true" or "false")
                writer.WriteBoolean(option.Name, option.Value == "true");
            else if (long.TryParse(option.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                writer.WriteNumber(option.Name, number);
            else
                writer.WriteString(option.Name, option.Value);
        }

        writer.WriteEndObject();
    }

    /// <summary>Writes a project as its submitter declared it.</summary>
    public static void WriteProject(Utf8JsonWriter writer, ProofReplayManifestProjectData project)
    {
        writer.WriteStartObject("project");
        writer.WriteString("name", project.Name);
        writer.WriteString("url", project.Url);
        writer.WriteString("commit", project.Commit);
        writer.WriteEndObject();
    }

    #endregion

    #region Tools

    private static void WriteStatementCheck(Utf8JsonWriter writer, ProofCertificateStatementCheckData? check)
    {
        if (check is null)
        {
            writer.WriteNull("statement_check");
            return;
        }

        writer.WriteStartObject("statement_check");
        ProofJsonOut.Text(writer, "outcome", check.Outcome);
        ProofJsonOut.Text(writer, "message", check.Message is null ? null : ProofDocumentText.Kept(check.Message));
        writer.WriteString("function", check.Function);
        writer.WriteString("version", check.Version);
        writer.WriteString("kernel", check.Kernel);
        ProofJsonOut.TextsOrNull(writer, "axioms_used", check.AxiomsUsed);
        writer.WriteNumber("copies_asked", check.CopiesAsked);
        writer.WriteNumber("copies_completed", check.CopiesCompleted);
        writer.WriteNumber("machines_agreed", check.MachinesAgreed);
        writer.WriteString("settled_by", check.SettledBy);
        ProofJsonOut.Seconds(writer, "seconds", check.Seconds);
        ProofJsonOut.Number(writer, "peak_bytes", check.PeakBytes);
        writer.WriteEndObject();
    }

    private static void WriteMeta(Utf8JsonWriter writer, ProofExportMetaData? meta)
    {
        if (meta is null)
        {
            writer.WriteNull("meta");
            return;
        }

        writer.WriteStartObject("meta");
        writer.WriteString("exporter", meta.Exporter);
        writer.WriteString("exporter_version", meta.ExporterVersion);
        writer.WriteString("format", meta.Format);
        writer.WriteString("lean", meta.Lean);
        writer.WriteString("lean_githash", meta.LeanGithash);
        writer.WriteEndObject();
    }

    private static void WriteVerification(Utf8JsonWriter writer, ProofCertificateVerificationData verification)
    {
        writer.WriteStartObject();
        writer.WriteString("verification", verification.Verification);
        writer.WriteString("program", verification.Program);
        writer.WriteString("kernel", verification.Kernel);
        writer.WriteString("version", verification.Version);
        writer.WriteString("outcome", verification.Outcome);
        writer.WriteString("execution", verification.Execution);

        var ending = verification.Ending;
        if (ending is null)
        {
            writer.WriteNull("ending");
        }
        else
        {
            writer.WriteStartObject("ending");
            ProofJsonOut.Number(writer, "exit_code", ending.ExitCode);
            ProofJsonOut.Number(writer, "signal", ending.Signal);
            ProofJsonOut.Message(writer, "message", ending.Message);
            writer.WriteEndObject();
        }

        writer.WriteNumber("copies_asked", verification.CopiesAsked);
        writer.WriteNumber("copies_completed", verification.CopiesCompleted);
        writer.WriteNumber("machines_agreed", verification.MachinesAgreed);
        writer.WriteString("settled_by", verification.SettledBy);
        ProofJsonOut.Seconds(writer, "seconds", verification.Seconds);
        ProofJsonOut.Number(writer, "peak_bytes", verification.PeakBytes);

        if (verification.Caps is null)
        {
            writer.WriteNull("caps");
        }
        else
        {
            writer.WriteStartObject("caps");
            writer.WriteNumber("memory_bytes", verification.Caps.MemoryBytes);
            writer.WriteNumber("wall_seconds", verification.Caps.WallSeconds);
            writer.WriteEndObject();
        }

        ProofJsonOut.Counts(writer, "sandboxes", ProofResultWords.SANDBOXES, verification.Sandboxes);
        writer.WriteEndObject();
    }

    private static void WriteRecipe(Utf8JsonWriter writer, List<ProofCertificateRecipeStepData>? recipe)
    {
        if (recipe is null)
        {
            writer.WriteNull("recipe");
            return;
        }

        writer.WriteStartArray("recipe");
        foreach (var step in recipe)
        {
            writer.WriteStartObject();
            writer.WriteString("program", step.Program);
            writer.WriteString("version", step.Version);
            ProofJsonOut.Texts(writer, "arguments", step.Arguments);
            ProofJsonOut.Texts(writer, "inputs", step.Inputs);
            writer.WriteStartObject("resources");
            writer.WriteNumber("threads", step.Threads);
            writer.WriteNumber("memory_bytes", step.MemoryBytes);
            writer.WriteNumber("wall_seconds", step.WallSeconds);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    #endregion
}
