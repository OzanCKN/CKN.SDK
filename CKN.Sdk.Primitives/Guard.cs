using System;
using System.Diagnostics.CodeAnalysis;

namespace CKN.Sdk.Primitives
{
    /// <summary>
    /// Argument checks that throw the standard argument exceptions. Use them at public API boundaries for programming
    /// errors; use <see cref="Result"/> for expected failures such as untrusted input.
    /// </summary>
    public static class Guard
    {
        /// <summary>Throws when <paramref name="value"/> is <see langword="null"/>.</summary>
        /// <returns>The non-null value, so the call can be used in an assignment.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="value"/> is null.</exception>
        public static T NotNull<T>([NotNull] T? value, string paramName)
            where T : class
        {
            if (value is null)
            {
                throw new ArgumentNullException(paramName);
            }

            return value;
        }

        /// <summary>Throws when <paramref name="value"/> is null or empty.</summary>
        /// <exception cref="ArgumentException"><paramref name="value"/> is null or empty.</exception>
        public static string NotNullOrEmpty([NotNull] string? value, string paramName)
        {
            if (value is null)
            {
                throw new ArgumentNullException(paramName);
            }

            if (value.Length == 0)
            {
                throw new ArgumentException("Value must not be empty.", paramName);
            }

            return value!;
        }

        /// <summary>Throws when <paramref name="value"/> is negative.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is negative.</exception>
        public static int NotNegative(int value, string paramName)
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(paramName, value, "Value must not be negative.");
            }

            return value;
        }

        /// <summary>Throws when <paramref name="value"/> is negative.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is negative.</exception>
        public static long NotNegative(long value, string paramName)
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(paramName, value, "Value must not be negative.");
            }

            return value;
        }

        /// <summary>Throws when <paramref name="value"/> is zero or negative.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is not positive.</exception>
        public static int Positive(int value, string paramName)
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(paramName, value, "Value must be positive.");
            }

            return value;
        }

        /// <summary>Throws when <paramref name="value"/> is outside [<paramref name="minInclusive"/>, <paramref name="maxInclusive"/>].</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is out of range.</exception>
        public static int InRange(int value, int minInclusive, int maxInclusive, string paramName)
        {
            if (value < minInclusive || value > maxInclusive)
            {
                throw new ArgumentOutOfRangeException(paramName, value, "Value must be between " + minInclusive.ToString(System.Globalization.CultureInfo.InvariantCulture) + " and " + maxInclusive.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".");
            }

            return value;
        }

        /// <summary>Throws when <paramref name="value"/> is outside [<paramref name="minInclusive"/>, <paramref name="maxInclusive"/>].</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is out of range.</exception>
        public static long InRange(long value, long minInclusive, long maxInclusive, string paramName)
        {
            if (value < minInclusive || value > maxInclusive)
            {
                throw new ArgumentOutOfRangeException(paramName, value, "Value must be between " + minInclusive.ToString(System.Globalization.CultureInfo.InvariantCulture) + " and " + maxInclusive.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".");
            }

            return value;
        }
    }
}
