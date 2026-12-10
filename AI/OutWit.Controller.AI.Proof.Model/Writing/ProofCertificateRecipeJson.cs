using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Certificate;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofJsonRead;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// A reader's recipe as a certificate carries it, <c>recheck.recipe</c>: written step by step with every member a step
/// has (an empty list or null where it has none), and read back from a document the validator did not write, a member
/// that is missing or of another kind read as none, never an exception.
/// </summary>
internal static class ProofCertificateRecipeJson
{
    #region Functions

    /// <summary>Writes <c>recipe</c>, or null.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="recipe">The recipe; null for none.</param>
    public static void Write(Utf8JsonWriter writer, List<ProofCertificateRecipeStepData>? recipe)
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
            ProofJsonOut.Texts(writer, "platforms", step.Platforms);
            ProofJsonOut.Text(writer, "folder", step.Folder);
            writer.WriteStartArray("environment");
            foreach (var variable in step.Environment ?? [])
            {
                writer.WriteStartObject();
                writer.WriteString("name", variable.Name);
                writer.WriteString("value", variable.Value);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            ProofJsonOut.Texts(writer, "arguments", step.Arguments);
            ProofJsonOut.Text(writer, "output", step.Output);
            writer.WriteStartArray("checks");
            foreach (var check in step.Checks ?? [])
            {
                writer.WriteStartObject();
                writer.WriteString("path", check.Path);
                writer.WriteString("sha256", check.Sha256);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            ProofJsonOut.Texts(writer, "inputs", step.Inputs);
            writer.WriteStartObject("resources");
            writer.WriteNumber("threads", step.Threads);
            writer.WriteNumber("memory_bytes", step.MemoryBytes);
            writer.WriteNumber("wall_seconds", step.WallSeconds);
            writer.WriteEndObject();
            ProofJsonOut.Text(writer, "verification", step.Verification);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    /// <summary>A step of a recipe as a document holds it; a member that is missing or of another kind is none.</summary>
    /// <param name="step">The step's element.</param>
    /// <returns>The step.</returns>
    public static ProofCertificateRecipeStepData Read(JsonElement step)
    {
        return new ProofCertificateRecipeStepData
        {
            Program = Text(step, "program") ?? "",
            Version = Text(step, "version") ?? "",
            Platforms = [.. Texts(step, "platforms")],
            Folder = Text(step, "folder"),
            Environment = [.. Items(step, "environment").Select(variable => new ProofCertificateVariableData { Name = Text(variable, "name") ?? "", Value = Text(variable, "value") ?? "" })],
            Arguments = [.. Texts(step, "arguments")],
            Output = Text(step, "output"),
            Checks = [.. Items(step, "checks").Select(check => new ProofCertificateCheckData { Path = Text(check, "path") ?? "", Sha256 = Text(check, "sha256") ?? "" })],
            Inputs = [.. Texts(step, "inputs")],
            Threads = (int)Math.Clamp(Number(step, "resources", "threads") ?? 0, 0, int.MaxValue),
            MemoryBytes = Number(step, "resources", "memory_bytes") ?? 0,
            WallSeconds = Number(step, "resources", "wall_seconds") ?? 0,
            Verification = Text(step, "verification")
        };
    }

    #endregion
}
