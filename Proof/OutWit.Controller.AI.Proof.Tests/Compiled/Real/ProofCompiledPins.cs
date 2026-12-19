namespace OutWit.Controller.AI.Proof.Tests.Compiled.Real;

/// <summary>
/// The pins of the projects of the compiled form (<c>Compiled/Real/pins.env</c>, which kits.py builds them by), read
/// from the tests' output folder: what each must declare and the export its compiled files must give.
/// </summary>
internal static class ProofCompiledPins
{
    #region Fields

    private static readonly Lazy<IReadOnlyDictionary<string, string>> PINS = new(Read);

    #endregion

    #region Functions

    /// <summary>A pin of a project, by its key without the project's prefix.</summary>
    /// <param name="project">The project: <c>pfr</c>, <c>carleson</c>, <c>grh</c>.</param>
    /// <param name="key">The key, as <c>EXPORT_SHA256</c>.</param>
    /// <returns>The value.</returns>
    public static string Of(string project, string key)
    {
        return PINS.Value[project.ToUpperInvariant() + "_" + key];
    }

    #endregion

    #region Tools

    private static IReadOnlyDictionary<string, string> Read()
    {
        var pins = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Compiled", "Real", "pins.env")))
        {
            var text = line.Trim();
            var at = text.IndexOf('=');
            if (text.Length > 0 && text[0] != '#' && at > 0)
                pins[text[..at]] = text[(at + 1)..];
        }

        return pins;
    }

    #endregion
}
