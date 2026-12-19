using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OutWit.Controller.Matrices.Model.Interfaces;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Matrices.Utils
{
    internal static class VectorsUtils
    {
        #region Functions

        /// <summary>
        /// Puts vectors into a collection variable, or into a variable of objects. A collection of dense vectors refuses sparse ones
        /// and the other way round, and keeps what it had; an engine before Data 1.1.6 answers "taken"
        /// all the same, so the collection is read back.
        /// </summary>
        /// <param name="me">The variables.</param>
        /// <param name="reference">The variable.</param>
        /// <param name="vectors">The vectors.</param>
        /// <returns>True when the variable holds the vectors.</returns>
        public static bool TrySetVectors(this IWitVariablesCollection me, string? reference, IReadOnlyList<IWitVector<double>> vectors)
        {
            // A variable of objects is not a collection and takes the list as its value.
            if (!me.TrySetCollection(reference, vectors))
                me.TrySetValue(reference, vectors);

            return me.TryGetObject(reference, out object? held)
                   && held is IEnumerable values
                   && values.Cast<object?>().SequenceEqual(vectors);
        }

        #endregion
    }
}
