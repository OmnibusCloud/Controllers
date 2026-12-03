using MemoryPack;

namespace OutWit.Controller.AI.Proof.Model.Wire;

/// <summary>
/// Says of a member that its number may be missing and is written by <see cref="ProofOptionalFormatter{T}"/>.
/// </summary>
/// <typeparam name="T">The number's type.</typeparam>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ProofOptionalAttribute<T> : MemoryPackCustomFormatterAttribute<ProofOptionalFormatter<T>, T?> where T : unmanaged
{
    #region Functions

    /// <summary>The formatter.</summary>
    /// <returns>The one there is.</returns>
    public override ProofOptionalFormatter<T> GetFormatter()
    {
        return ProofOptionalFormatter<T>.INSTANCE;
    }

    #endregion
}
