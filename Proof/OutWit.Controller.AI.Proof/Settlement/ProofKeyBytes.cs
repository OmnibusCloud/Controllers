using System.Globalization;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// A key of the run as its 32 bytes. The plans and the documents hold one for every challenge and every confirmation
/// of a set of a million items: as text each would take five times as much.
/// </summary>
/// <param name="High">Its first half.</param>
/// <param name="Low">Its second half.</param>
internal readonly record struct ProofKeyBytes(UInt128 High, UInt128 Low)
{
    #region Constants

    private const int HALF = 32;

    #endregion

    #region Functions

    /// <summary>Reads a key of the controller's own making.</summary>
    /// <param name="key">64 hexadecimal digits.</param>
    /// <returns>Its bytes.</returns>
    public static ProofKeyBytes Of(string key)
    {
        return new ProofKeyBytes(UInt128.Parse(key.AsSpan(0, HALF), NumberStyles.HexNumber, CultureInfo.InvariantCulture), UInt128.Parse(key.AsSpan(HALF), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }

    #endregion
}
