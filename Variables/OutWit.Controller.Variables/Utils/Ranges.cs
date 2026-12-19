using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace OutWit.Controller.Variables.Utils
{
    /// <summary>
    /// The numbers of a range: the first one, and every further step below the end. They are counted
    /// before the first is made, and each is computed from its place. Adding the step up instead ran
    /// past the end of a type's numbers and began again at their start, for ever, and gathered the
    /// rounding of every step before it.
    /// </summary>
    internal static class Ranges
    {
        #region Constants

        /// <summary>The most values a range may have. One line of a script must not take the memory of the machine it runs on.</summary>
        public const int MAX_COUNT = 100_000_000;

        // How far the quotient of a range may be off, in units of the type's own precision.
        private const double ROUNDING_STEPS = 4;

        private const string ERROR_STEP = "The step of a range must be above zero, got {0}.";

        private const string ERROR_ORDER = "The end of a range must not be below its start, got {0} to {1}.";

        private const string ERROR_NOT_FINITE = "A range needs finite numbers, got {0} to {1} by {2}.";

        private const string ERROR_COUNT = "The range from {0} to {1} by {2} has more than {3} values.";

        private const string ERROR_PRECISION = "The step {2} is lost in numbers as large as those from {0} to {1}.";

        #endregion

        #region Functions

        /// <summary>
        /// The values of a range of whole numbers.
        /// </summary>
        /// <param name="from">The first value.</param>
        /// <param name="to">The end, not included.</param>
        /// <param name="step">The distance between two values.</param>
        /// <returns>The values; none when the range ends where it starts.</returns>
        /// <exception cref="ArgumentException">There is no such range, or it is too long.</exception>
        public static IReadOnlyList<T> Whole<T>(T from, T to, T step) where T : IBinaryInteger<T>
        {
            Check(from, to, step);

            Int128 first = Int128.CreateChecked(from);
            Int128 distance = Int128.CreateChecked(step);
            Int128 count = (Int128.CreateChecked(to) - first + distance - 1) / distance;

            var values = new T[Count(count <= MAX_COUNT, (int)Int128.Min(count, MAX_COUNT), from, to, step)];
            for (int index = 0; index < values.Length; index++)
                values[index] = T.CreateChecked(first + index * distance);

            return values;
        }

        /// <summary>
        /// The values of a range of decimals.
        /// </summary>
        /// <param name="from">The first value.</param>
        /// <param name="to">The end, not included.</param>
        /// <param name="step">The distance between two values.</param>
        /// <returns>The values; none when the range ends where it starts.</returns>
        /// <exception cref="ArgumentException">There is no such range, or it is too long.</exception>
        public static IReadOnlyList<decimal> Decimals(decimal from, decimal to, decimal step)
        {
            Check(from, to, step);

            // As doubles first: the exact quotient may be beyond a decimal.
            bool fits = ((double)to - (double)from) / (double)step <= MAX_COUNT;

            var values = new decimal[Count(fits, fits ? (int)Math.Ceiling((to - from) / step) : 0, from, to, step)];
            for (int index = 0; index < values.Length; index++)
                values[index] = index == 0 ? from : from + index * step;

            return values;
        }

        /// <summary>
        /// The values of a range of floating-point numbers. The end is not included although the
        /// rounding of the numbers may put the last step a hair below it.
        /// </summary>
        /// <param name="from">The first value.</param>
        /// <param name="to">The end, not included.</param>
        /// <param name="step">The distance between two values.</param>
        /// <returns>The values; none when the range ends where it starts.</returns>
        /// <exception cref="ArgumentException">There is no such range, or it is too long.</exception>
        public static IReadOnlyList<T> Floating<T>(T from, T to, T step) where T : IBinaryFloatingPointIeee754<T>
        {
            if (!T.IsFinite(from) || !T.IsFinite(to) || !T.IsFinite(step))
                throw new ArgumentException(Text(ERROR_NOT_FINITE, from, to, step));

            Check(from, to, step);

            double first = double.CreateChecked(from);
            double last = double.CreateChecked(to);
            double distance = double.CreateChecked(step);

            double precision = double.CreateChecked(T.BitIncrement(T.One) - T.One);
            double rounding = ROUNDING_STEPS * precision * (Math.Abs(first) + Math.Abs(last)) / distance;
            if (rounding >= 0.5)
                throw new ArgumentException(Text(ERROR_PRECISION, from, to, step));

            double count = Math.Ceiling((last - first) / distance - rounding);

            var values = new T[Count(count <= MAX_COUNT, (int)Math.Min(count, MAX_COUNT), from, to, step)];
            for (int index = 0; index < values.Length; index++)
                values[index] = T.CreateChecked(first + index * distance);

            return values;
        }

        private static void Check<T>(T from, T to, T step) where T : INumber<T>
        {
            if (step <= T.Zero)
                throw new ArgumentException(Text(ERROR_STEP, step));

            if (to < from)
                throw new ArgumentException(Text(ERROR_ORDER, from, to));
        }

        private static int Count<T>(bool fits, int count, T from, T to, T step)
        {
            return fits ? Math.Max(count, 0) : throw new ArgumentException(Text(ERROR_COUNT, from, to, step, MAX_COUNT));
        }

        private static string Text(string format, params object?[] values)
        {
            return string.Format(CultureInfo.InvariantCulture, format, values);
        }

        #endregion
    }
}
