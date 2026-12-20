using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>What the adapters share: which failure is the node's own, the labels of their folders, the reading of a call and of the job's variables, and the setting of a collection.</summary>
internal static class ProofAdapterTools
{
    #region Constants

    /// <summary>The label of a package's folder.</summary>
    public const string WORK_LABEL = "proof-package";

    /// <summary>The label of a benchmark's folder.</summary>
    public const string BENCHMARK_LABEL = "proof-benchmark";

    /// <summary>The label of the folder of the host's activities of a run.</summary>
    public const string RUN_LABEL = "proof-run";

    /// <summary>The label of the folder the host splits a set in.</summary>
    public const string SPLIT_LABEL = "proof-split";

    #endregion

    #region Functions

    /// <summary>
    /// Whether what ended a package's work is a failure of the node's own, to be given back as its answer
    /// (<see cref="Node.ProofNodeFaults.Own"/>): any but the cancel of the job. A time of the node's that ran out looks like a
    /// cancel and is none.
    /// </summary>
    /// <param name="exception">What ended it.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>True for such a failure.</returns>
    public static bool IsOwn(Exception exception, CancellationToken token)
    {
        return exception is not OperationCanceledException || !token.IsCancellationRequested;
    }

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

    /// <summary>
    /// The parameters of a call of which one is a word: a text as the script writes it, or a variable's
    /// reference; every other one must be a reference.
    /// </summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <param name="logger">Told of a call that is another one.</param>
    /// <param name="word">The place of the word among them, from 0.</param>
    /// <param name="names">The parameters' names, in order.</param>
    /// <returns>The word's parameter, and the references in order, null in its place.</returns>
    /// <exception cref="ArgumentException">There is another number of parameters, or one is of another kind.</exception>
    public static (IWitParameter Word, IReadOnlyList<IWitReference?> References) Worded(IWitParameter[] parameters, ILogger logger, int word, params string[] names)
    {
        var wrong = parameters.Length != names.Length
            ? -1
            : Array.FindIndex(parameters, parameter => parameter != parameters[word] && parameter is not IWitReference);

        if (parameters.Length == names.Length && wrong < 0 && parameters[word].IsStringOrReference())
            return (parameters[word], [.. parameters.Select((parameter, place) => place == word ? null : (IWitReference)parameter)]);

        var problem = parameters.Length != names.Length ? $"Expected {names.Length} parameter(s), got {parameters.Length}."
            : wrong >= 0 ? $"Parameter '{names[wrong]}' must be a variable reference."
            : $"Parameter '{names[word]}' must be a text.";
        logger.LogError("Proof: a call that cannot be read: {Problem}", problem);
        throw new ArgumentException(problem);
    }

    /// <summary>The word a parameter names.</summary>
    /// <param name="pool">The job's variables.</param>
    /// <param name="parameter">The parameter.</param>
    /// <param name="words">The words there are.</param>
    /// <param name="name">The parameter's name, for the message.</param>
    /// <returns>The word, one of those.</returns>
    /// <exception cref="InvalidOperationException">It is another one.</exception>
    public static string Word(IWitVariablesCollection pool, IWitParameter? parameter, IEnumerable<string> words, string name)
    {
        var known = words.ToList();
        return pool.TryGetString(parameter, out var word) && known.Contains(word ?? "", StringComparer.Ordinal)
            ? word!
            : throw new InvalidOperationException($"Parameter '{name}' is none of its words: {string.Join(", ", known)}.");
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

    /// <summary>The options of a replay a parameter names; a new instance of the defaults when it names none.</summary>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The parameter's reference.</param>
    /// <returns>The options.</returns>
    public static ProofReplayOptionsData ReplayOptions(IWitVariablesCollection pool, IWitReference? reference)
    {
        return pool.TryGetValue(reference, out ProofReplayOptionsData? options) && options != null ? options : new ProofReplayOptionsData();
    }

    /// <summary>
    /// Sets a collection variable to a list of the values: the one way an adapter sets a collection. A server keeps
    /// a job's variables by the type each value has at run time, and MemoryPack knows a <see cref="List{T}"/> of the
    /// model's types; it does not know the type the compiler makes of a collection expression typed as an interface,
    /// nor an iterator or a query. So whatever the values are, the variable gets a list of its own, copied here.
    /// </summary>
    /// <typeparam name="T">What an item is.</typeparam>
    /// <param name="pool">The job's variables.</param>
    /// <param name="reference">The variable's name.</param>
    /// <param name="values">The items, in their order.</param>
    /// <returns>True when the variable took them; false when there is no collection of that name, or it did not take them.</returns>
    public static bool TrySetList<T>(IWitVariablesCollection pool, string? reference, IEnumerable<T> values)
    {
        return pool.TrySetCollection(reference, new List<T>(values));
    }

    #endregion
}
