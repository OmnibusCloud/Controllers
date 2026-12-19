using System.Globalization;

namespace OutWit.Controller.AI.Proof.Tests.Replay.Real;

/// <summary>
/// The pins of the full stage's real inputs (<c>Replay/Real/pins.env</c>, which <c>kits.sh</c> holds them to):
/// the kits' Lean, theorems and the changes the tests make, the sizes and digests of their exports.
/// </summary>
internal sealed class ProofReplayPins
{
    #region Constants

    /// <summary>Kit PFR.</summary>
    public const string PFR = "PFR";

    /// <summary>Kit Carleson.</summary>
    public const string CARLESON = "CARLESON";

    /// <summary>The shorter RH/GRH formalization.</summary>
    public const string GRH = "GRH";

    #endregion

    #region Fields

    private readonly Dictionary<string, string> m_pins;

    #endregion

    #region Constructors

    private ProofReplayPins(Dictionary<string, string> pins)
    {
        m_pins = pins;
    }

    #endregion

    #region Functions

    /// <summary>Reads the pins from the tests' folder.</summary>
    /// <returns>The pins.</returns>
    public static ProofReplayPins Read()
    {
        var pins = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in File.ReadAllLines(Path.Combine(TestContext.CurrentContext.TestDirectory, "Replay", "Real", "pins.env")))
        {
            var text = line.Trim();
            var equals = text.IndexOf('=');
            if (text.Length == 0 || text.StartsWith('#') || equals <= 0)
                continue;

            pins[text[..equals]] = text[(equals + 1)..];
        }

        return new ProofReplayPins(pins);
    }

    /// <summary>A pin by its name.</summary>
    /// <param name="name">The name.</param>
    /// <returns>Its value; empty when there is none.</returns>
    public string Of(string name)
    {
        return m_pins.GetValueOrDefault(name, "");
    }

    /// <summary>A kit's pin.</summary>
    /// <param name="kit">The kit.</param>
    /// <param name="name">The pin's name behind the kit's.</param>
    /// <returns>Its value; empty when there is none.</returns>
    public string Of(string kit, string name)
    {
        return Of(kit + "_" + name);
    }

    /// <summary>A kit's main theorems.</summary>
    /// <param name="kit">The kit.</param>
    /// <returns>The theorems, in order.</returns>
    public List<string> Theorems(string kit)
    {
        return [.. Of(kit, "THEOREMS").Split(',', StringSplitOptions.RemoveEmptyEntries)];
    }

    /// <summary>The size and the SHA-256 a pin of an export states.</summary>
    /// <param name="kit">The kit.</param>
    /// <param name="part">The part: <c>SOLUTION</c>, <c>CHALLENGE</c>, <c>WORDING</c>, <c>NEGATIVE</c>.</param>
    /// <returns>The size and the digest; 0 and "-" for a part with no pin yet.</returns>
    public (long Bytes, string Sha256) Export(string kit, string part)
    {
        var fields = Of(kit, part).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return fields.Length == 2 && long.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out var bytes) ? (bytes, fields[1]) : (0, "-");
    }

    #endregion
}
