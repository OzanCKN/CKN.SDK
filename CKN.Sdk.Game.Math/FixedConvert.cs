// Floating point is banned in simulation code (DET-01). These conversions exist only for the presentation layer and
// tools: rendering positions, UI text, and quantising pointer input to the command grid before it is sent (DET-14).
#pragma warning disable RS0030

namespace CKN.Sdk.Game.Math
{
    /// <summary>
    /// Conversions between <see cref="Fixed64"/> and floating point for presentation and tools. <b>Never call these from
    /// simulation code</b>: the simulation assembly bans <c>float</c> and <c>double</c> with an analyzer.
    /// </summary>
    /// <remarks>
    /// A float value entering the simulation must be converted once, on the machine that produced it (for example the
    /// clicked ground point), and then travel as <see cref="Fixed64"/> inside a command. Every machine then uses the
    /// same fixed-point value.
    /// </remarks>
    public static class FixedConvert
    {
        private const double RawScale = 65536.0;
        private const float RawScaleSingle = 65536f;

        /// <summary>Converts to <see cref="float"/> (nearest representable value).</summary>
        public static float ToSingle(Fixed64 value) => value.RawValue / RawScaleSingle;

        /// <summary>Converts to <see cref="double"/> (exact for |value| &lt; 2^37).</summary>
        public static double ToDouble(Fixed64 value) => value.RawValue / RawScale;

        /// <summary>Converts from <see cref="double"/>, rounding half away from zero and saturating at the range limits; NaN becomes 0.</summary>
        public static Fixed64 FromDouble(double value)
        {
            if (double.IsNaN(value))
            {
                return Fixed64.Zero;
            }

            double scaled = value * RawScale;
            if (scaled >= 9.2233720368547758E18)
            {
                return Fixed64.MaxValue;
            }

            if (scaled <= -9.2233720368547758E18)
            {
                return Fixed64.MinValue;
            }

            return Fixed64.FromRaw((long)(scaled >= 0 ? scaled + 0.5 : scaled - 0.5));
        }

        /// <summary>Converts from <see cref="float"/>, rounding half away from zero and saturating; NaN becomes 0.</summary>
        public static Fixed64 FromSingle(float value) => FromDouble(value);
    }
}
