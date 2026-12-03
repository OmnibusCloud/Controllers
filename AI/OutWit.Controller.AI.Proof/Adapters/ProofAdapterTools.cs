using Microsoft.Extensions.Logging;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>What the adapters share: the fixed words of a node's own failure, the labels of their folders, the reading of a call.</summary>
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

    #endregion

    #region Functions

    /// <summary>
    /// The one parameter of a call, which must be a variable's reference.
    /// </summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <param name="name">The parameter's name, for the message.</param>
    /// <param name="logger">Told of a call that is another one.</param>
    /// <returns>The reference.</returns>
    /// <exception cref="ArgumentException">There is another number of parameters, or it is no reference.</exception>
    public static IWitReference Reference(IWitParameter[] parameters, string name, ILogger logger)
    {
        var problem = parameters.Length != 1 ? $"Expected 1 parameter(s), got {parameters.Length}."
            : parameters[0] is not IWitReference ? $"Parameter '{name}' must be a variable reference."
            : "";
        if (problem.Length == 0)
            return (IWitReference)parameters[0];

        logger.LogError("Proof: a call that cannot be read: {Problem}", problem);
        throw new ArgumentException(problem);
    }

    #endregion
}
