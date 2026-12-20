using System;
using System.Collections.Generic;

namespace CashEngine.Core
{
    /// <summary>Argument validation helpers. Kept dependency-free.</summary>
    public static class Guard
    {
        public static T NotNull<T>(T value, string paramName)
        {
            if (value == null) throw new ArgumentNullException(paramName);
            return value;
        }

        public static string NotNullOrEmpty(string value, string paramName)
        {
            if (string.IsNullOrEmpty(value))
                throw new ArgumentException("Value must not be null or empty.", paramName);
            return value;
        }

        public static string NotNullOrWhiteSpace(string value, string paramName)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Value must not be null or whitespace.", paramName);
            return value;
        }

        public static double InRange(double value, double min, double max, string paramName)
        {
            if (value < min || value > max)
                throw new ArgumentOutOfRangeException(paramName, value,
                    $"Value must be within [{min}, {max}].");
            return value;
        }

        public static int NonNegative(int value, string paramName)
        {
            if (value < 0) throw new ArgumentOutOfRangeException(paramName, value, "Value must be >= 0.");
            return value;
        }

        public static IReadOnlyCollection<T> NotEmpty<T>(IReadOnlyCollection<T> collection, string paramName)
        {
            if (collection == null || collection.Count == 0)
                throw new ArgumentException("Collection must not be empty.", paramName);
            return collection;
        }
    }
}
