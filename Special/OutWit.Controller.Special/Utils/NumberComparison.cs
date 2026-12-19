using System;
using System.Numerics;
using OutWit.Engine.Data.Constants;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Special.Utils
{
    /// <summary>
    /// Compares two numbers of a script by their value, whatever .NET types they have. A constant
    /// is read in the type of the number beside it: the engine reads a whole constant as an integer
    /// and one with a fraction as a double, so <c>x == 0.1</c> for a <c>Float</c> would compare two
    /// different approximations. Numbers of different types are compared as decimals, which hold
    /// every integer type exactly, or as doubles when one of them is a float or a double.
    /// </summary>
    internal static class NumberComparison
    {
        #region Functions

        /// <summary>
        /// Compares the values of two parameters when both are numbers.
        /// </summary>
        /// <param name="left">The left parameter.</param>
        /// <param name="leftValue">Its value.</param>
        /// <param name="right">The right parameter.</param>
        /// <param name="rightValue">Its value.</param>
        /// <param name="order">Below, equal to or above zero, as left is to right; null when one of them is not a number (NaN), which is in no order with anything.</param>
        /// <returns>True when both are numbers.</returns>
        public static bool TryCompare(IWitParameter? left, object? leftValue, IWitParameter? right, object? rightValue, out int? order)
        {
            order = null;

            if (!IsNumber(leftValue) || !IsNumber(rightValue))
                return false;

            object leftNumber = Read(left, leftValue!, rightValue!);
            object rightNumber = Read(right, rightValue!, leftValue!);

            if (leftNumber is float leftFloat && rightNumber is float rightFloat)
                order = Order(leftFloat, rightFloat);
            else if (IsFloating(leftNumber) || IsFloating(rightNumber))
                order = Order(Convert.ToDouble(leftNumber), Convert.ToDouble(rightNumber));
            else
                order = Convert.ToDecimal(leftNumber).CompareTo(Convert.ToDecimal(rightNumber));

            return true;
        }

        private static object Read(IWitParameter? parameter, object value, object other)
        {
            if (parameter is not WitConstantNumeric constant)
                return value;

            try
            {
                return other switch
                {
                    float => constant.GetValue<float>(),
                    double => constant.GetValue<double>(),
                    _ => constant.GetValue<decimal>()
                };
            }
            catch (Exception)
            {
                // Beyond the range of that type: the value the engine read for it decides.
                return value;
            }
        }

        private static int? Order<T>(T left, T right) where T : IFloatingPoint<T>
        {
            return T.IsNaN(left) || T.IsNaN(right) ? null : left.CompareTo(right);
        }

        private static bool IsFloating(object value)
        {
            return value is float or double;
        }

        private static bool IsNumber(object? value)
        {
            return value is sbyte or byte or short or ushort or int or uint or long or ulong or decimal || value != null && IsFloating(value);
        }

        #endregion
    }
}
