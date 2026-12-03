using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>What the host's adapters share: reading their arguments from the job's variables.</summary>
internal static class ProofHostTools
{
    #region Functions

    /// <summary>The blob a parameter names.</summary>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The parameter's reference.</param>
    /// <param name="name">The parameter's name, for the message.</param>
    /// <returns>The blob's id.</returns>
    /// <exception cref="InvalidOperationException">The variable names no blob.</exception>
    public static Guid Blob(IWitVariablesCollection pool, IWitReference? reference, string name)
    {
        if (!pool.TryGetValue(reference, out Guid blobId) || blobId == Guid.Empty)
            throw new InvalidOperationException($"Failed to get parameter '{name}'.");

        return blobId;
    }

    /// <summary>The options a parameter names; a new instance of the defaults when it names none.</summary>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The parameter's reference.</param>
    /// <returns>The options.</returns>
    public static ProofCheckOptionsData Options(IWitVariablesCollection pool, IWitReference? reference)
    {
        return pool.TryGetValue(reference, out ProofCheckOptionsData? options) && options != null ? options : new ProofCheckOptionsData();
    }

    /// <summary>The parameters of a call, each of which must be a variable's reference.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <param name="names">Their names, in order.</param>
    /// <returns>The references, in order.</returns>
    /// <exception cref="ArgumentException">There is another number of parameters, or one is no reference.</exception>
    public static IReadOnlyList<IWitReference> References(IWitParameter[] parameters, params string[] names)
    {
        if (parameters.Length != names.Length)
            throw new ArgumentException($"Expected {names.Length} parameter(s), got {parameters.Length}.");

        return [.. names.Select((name, at) => parameters[at] as IWitReference ?? throw new ArgumentException($"Parameter '{name}' must be a variable reference."))];
    }

    #endregion
}
