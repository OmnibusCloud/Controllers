using MemoryPack;

namespace OutWit.Controller.AI.Proof.Model.Wire;

/// <summary>
/// Writes a number that may be missing as one byte, whether there is one, and then the number.
/// MemoryPack's own form copies the value as it lies in memory, with the unused bytes beside it: two equal values
/// would be different bytes, and the unused ones whatever the machine that wrote them had there.
/// </summary>
/// <typeparam name="T">The number's type.</typeparam>
public sealed class ProofOptionalFormatter<T> : MemoryPackFormatter<T?> where T : unmanaged
{
    #region Constants

    /// <summary>The one formatter: it holds nothing.</summary>
    public static readonly ProofOptionalFormatter<T> INSTANCE = new();

    #endregion

    #region Functions

    /// <summary>Writes a number that may be missing.</summary>
    /// <typeparam name="TBufferWriter">What the bytes are written to.</typeparam>
    /// <param name="writer">The writer.</param>
    /// <param name="value">The number.</param>
    public override void Serialize<TBufferWriter>(ref MemoryPackWriter<TBufferWriter> writer, scoped ref T? value)
    {
        writer.WriteUnmanaged(value.HasValue);
        if (value.HasValue)
            writer.WriteUnmanaged(value.GetValueOrDefault());
    }

    /// <summary>Reads a number that may be missing.</summary>
    /// <param name="reader">The reader.</param>
    /// <param name="value">The number.</param>
    public override void Deserialize(ref MemoryPackReader reader, scoped ref T? value)
    {
        reader.ReadUnmanaged(out byte present);
        if (present > 1)
            MemoryPackSerializationException.ThrowInvalidPropertyCount(1, present);

        if (present == 0)
        {
            value = null;
            return;
        }

        reader.ReadUnmanaged(out T number);
        value = number;
    }

    #endregion
}
