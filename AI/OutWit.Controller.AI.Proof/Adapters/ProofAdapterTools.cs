using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>What the adapters share: the fixed words of a node's own failure, the labels of their folders, the reading of a call and of the job's variables.</summary>
internal static class ProofAdapterTools
{
    #region Constants

    /// <summary>
    /// What a failure of the node's own says to whoever reads the job's status: fixed words. What
    /// happened is in the node's log; an exception's own text can name a folder of the node.
    /// </summary>
    public const string NODE_FAILURE = "Proof: this node could not do the work for a reason of its own (its log says which)";

    /// <summary>The label of a package's folder.</summary>
    public const string WORK_LABEL = "proof-package";

    /// <summary>The label of a benchmark's folder.</summary>
    public const string BENCHMARK_LABEL = "proof-benchmark";

    /// <summary>The label of the folder the host splits a set in.</summary>
    public const string SPLIT_LABEL = "proof-split";

    #endregion

    #region Functions

    /// <summary>
    /// The parameters of a call, each of which must be a variable's reference.
    /// </summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <param name="logger">Told of a call that is another one.</param>
    /// <param name="names">The parameters' names, in order.</param>
    /// <returns>The references, in order.</returns>
    /// <exception cref="ArgumentException">There is another number of parameters, or one is no reference.</exception>
    public static IReadOnlyList<IWitReference> References(IWitParameter[] parameters, ILogger logger, params string[] names)
    {
        var references = parameters.OfType<IWitReference>().ToList();
        if (parameters.Length == names.Length && references.Count == names.Length)
            return references;

        var problem = parameters.Length != names.Length
            ? $"Expected {names.Length} parameter(s), got {parameters.Length}."
            : $"Parameter '{names[Array.FindIndex(parameters, parameter => parameter is not IWitReference)]}' must be a variable reference.";
        logger.LogError("Proof: a call that cannot be read: {Problem}", problem);
        throw new ArgumentException(problem);
    }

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

    #endregion
}
