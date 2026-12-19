using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Special.Utils
{
    /// <summary>
    /// Puts a list into the collection a call returns into and sees that it is there. A typed
    /// collection takes a list whole or not at all: one null, or one value of another type than its
    /// elements, and it keeps the values it had. The collection is read back, because an engine
    /// before Data 1.1.6 answers "taken" whatever the collection did.
    /// </summary>
    internal static class ReturnCollection
    {
        #region Constants

        private const string ERROR_NOT_TAKEN = "The return collection '{0}' did not take the {1} value(s) of {2}: {3}.";

        private const string ERROR_TYPE = "value {0} is {1}, the collection holds {2}";

        private const string ERROR_UNKNOWN = "the collection refused the list";

        #endregion

        #region Functions

        /// <summary>
        /// Stores the results of a call. A call that returns into nothing, or into a variable that
        /// is not a collection, stores nothing.
        /// </summary>
        /// <param name="pool">The variables.</param>
        /// <param name="reference">The variable the call returns into.</param>
        /// <param name="results">The results.</param>
        /// <param name="activity">The activity, for the message.</param>
        /// <exception cref="InvalidOperationException">The collection does not hold the results.</exception>
        public static void Store(IWitVariablesCollection pool, string? reference, List<object?> results, string activity)
        {
            pool.TrySetCollection(reference, results);

            if (string.IsNullOrEmpty(reference) || pool.FirstOrDefault(variable => variable.Name == reference) is not IWitCollection collection)
                return;

            if (collection.Value is IEnumerable held && held.Cast<object?>().SequenceEqual(results))
                return;

            throw new InvalidOperationException(string.Format(ERROR_NOT_TAKEN, reference, results.Count, activity, Reason(collection, results)));
        }

        private static string Reason(IWitCollection collection, List<object?> results)
        {
            Type? element = collection.GetType().GetInterfaces()
                .Where(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
                .Select(type => type.GetGenericArguments()[0])
                .FirstOrDefault();

            if (element == null)
                return ERROR_UNKNOWN;

            element = Nullable.GetUnderlyingType(element) ?? element;

            int refused = results.FindIndex(value => !element.IsInstanceOfType(value));

            return refused < 0
                ? ERROR_UNKNOWN
                : string.Format(ERROR_TYPE, refused + 1, results[refused] is { } value ? $"of type {value.GetType().Name}" : "null", element.Name);
        }

        #endregion
    }
}
