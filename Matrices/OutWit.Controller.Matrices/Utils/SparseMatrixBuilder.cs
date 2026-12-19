using System;
using System.Collections.Generic;
using System.Linq;
using OutWit.Controller.Matrices.Model;
using OutWit.Controller.Matrices.Model.Interfaces;

namespace OutWit.Controller.Matrices.Utils
{
    /// <summary>
    /// Builds a sparse matrix out of a script's tuples: <c>[row index, row]</c> for whole rows, or
    /// <c>[row index, column index, value]</c> for single elements. Every index is held to the matrix
    /// and no place is filled twice: an element that is out of it would be stored and never seen.
    /// </summary>
    internal static class SparseMatrixBuilder
    {
        #region Constants

        private const int ROW_LENGTH = 2;

        private const int ELEMENT_LENGTH = 3;

        private const int MAX_NAMED = 10;

        #endregion

        #region Functions

        /// <summary>
        /// Builds a matrix of whole rows or of single elements, as the first tuple has it. What is not
        /// given is zero.
        /// </summary>
        /// <param name="rowCount">The rows of the matrix.</param>
        /// <param name="columnCount">The columns of the matrix.</param>
        /// <param name="tuples">The tuples; null ones are left out.</param>
        /// <returns>The matrix.</returns>
        /// <exception cref="ArgumentException">A tuple has no place in the matrix.</exception>
        public static WitMatrixSparse<double> Build(int rowCount, int columnCount, IReadOnlyList<object?[]?> tuples)
        {
            return tuples.FirstOrDefault(tuple => tuple != null)?.Length == ELEMENT_LENGTH
                ? BuildFromElements(rowCount, columnCount, tuples)
                : BuildFromRows(rowCount, columnCount, tuples, complete: false);
        }

        /// <summary>
        /// Builds a matrix of whole rows.
        /// </summary>
        /// <param name="rowCount">The rows of the matrix.</param>
        /// <param name="columnCount">The columns of the matrix.</param>
        /// <param name="tuples">The tuples; null ones are left out.</param>
        /// <param name="complete">True when every row has to be given: a row that did not come back is then an error and not a row of zeros.</param>
        /// <returns>The matrix.</returns>
        /// <exception cref="ArgumentException">A tuple has no place in the matrix, or a row is missing.</exception>
        public static WitMatrixSparse<double> BuildFromRows(int rowCount, int columnCount, IReadOnlyList<object?[]?> tuples, bool complete)
        {
            CheckSize(rowCount, columnCount);

            var rows = new IWitVector<double>?[rowCount];
            var elements = new List<(int Row, int Column, double Value)>();

            for (int index = 0; index < tuples.Count; index++)
            {
                if (tuples[index] is not { } tuple)
                    continue;

                (int rowIndex, IWitVector<double> row) = Row(index, tuple);

                if (rowIndex < 0 || rowIndex >= rowCount)
                    throw new ArgumentException($"Tuple {index} gives row {rowIndex}, the matrix has {rowCount} (the first is 0).");

                if (rows[rowIndex] != null)
                    throw new ArgumentException($"Tuple {index} gives row {rowIndex} a second time.");

                // A shorter row is filled with zeros, as it always was; a product's rows are all whole.
                if (row.Count > columnCount || complete && row.Count != columnCount)
                    throw new ArgumentException($"Tuple {index} gives row {rowIndex} with {row.Count} elements, the matrix has {columnCount} columns.");

                rows[rowIndex] = row;
                elements.AddRange(row.GetNonZeroElements().Select(element => (rowIndex, element.Index, element.Value)));
            }

            if (complete)
                CheckComplete(rows);

            return WitMatrixSparse<double>.Create(rowCount, columnCount, elements);
        }

        private static WitMatrixSparse<double> BuildFromElements(int rowCount, int columnCount, IReadOnlyList<object?[]?> tuples)
        {
            CheckSize(rowCount, columnCount);

            var elements = new List<(int Row, int Column, double Value)>(tuples.Count);
            var places = new HashSet<(int, int)>(tuples.Count);

            for (int index = 0; index < tuples.Count; index++)
            {
                if (tuples[index] is not { } tuple)
                    continue;

                if (tuple.Length != ELEMENT_LENGTH || tuple[0] is not int row || tuple[1] is not int column || tuple[2] is not double value)
                    throw new ArgumentException($"Tuple {index} is not a row index, a column index and a Double: {Types(tuple)}.");

                if (row < 0 || row >= rowCount || column < 0 || column >= columnCount)
                    throw new ArgumentException($"Tuple {index} gives an element in row {row} and column {column}, the matrix has {rowCount} rows and {columnCount} columns (the first is 0).");

                if (!places.Add((row, column)))
                    throw new ArgumentException($"Tuple {index} gives the element in row {row} and column {column} a second time.");

                elements.Add((row, column, value));
            }

            return WitMatrixSparse<double>.Create(rowCount, columnCount, elements);
        }

        private static (int, IWitVector<double>) Row(int index, object?[] tuple)
        {
            if (tuple.Length == ROW_LENGTH && tuple[0] is int rowIndex)
            {
                if (tuple[1] is IWitVector<double> vector)
                    return (rowIndex, vector);

                // The rows of a product come as plain numbers (see GustavsonMultiply).
                if (tuple[1] is IReadOnlyList<double> values)
                    return (rowIndex, WitVector<double>.Create(values, VectorType.Row));
            }

            throw new ArgumentException($"Tuple {index} is not a row index and a row of Double: {Types(tuple)}.");
        }

        private static void CheckSize(int rowCount, int columnCount)
        {
            if (rowCount < 0 || columnCount < 0)
                throw new ArgumentException($"A matrix cannot have {rowCount} rows and {columnCount} columns.");
        }

        private static void CheckComplete(IReadOnlyList<IWitVector<double>?> rows)
        {
            var missing = Enumerable.Range(0, rows.Count).Where(row => rows[row] == null).ToList();
            if (missing.Count == 0)
                return;

            string named = string.Join(", ", missing.Take(MAX_NAMED));
            if (missing.Count > MAX_NAMED)
                named += ", ...";

            throw new ArgumentException($"{missing.Count} of {rows.Count} rows are missing: {named}.");
        }

        private static string Types(IReadOnlyList<object?> tuple)
        {
            return $"[{string.Join(", ", tuple.Select(value => value?.GetType().Name ?? "null"))}]";
        }

        #endregion
    }
}
