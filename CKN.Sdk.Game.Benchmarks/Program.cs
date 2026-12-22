using System.Diagnostics;
using System.Globalization;
using CKN.Sdk.Game.Math;

namespace CKN.Sdk.Game.Benchmarks;

/// <summary>
/// Compares the shipped Q48.16 <see cref="Fixed64"/> with a straightforward Q32.32 implementation of the same operations.
/// Each case runs over a fixed pseudo-random operand set typical for RTS simulation values (map coordinates up to ±4096,
/// speeds and factors up to ±64), so both formats see identical work.
/// </summary>
internal static class Program
{
    private const int Operands = 1 << 16;
    private const int Rounds = 200;

    private static int Main()
    {
        var random = new System.Random(20261222);
        var q16A = new Fixed64[Operands];
        var q16B = new Fixed64[Operands];
        var q32A = new long[Operands];
        var q32B = new long[Operands];
        for (int i = 0; i < Operands; i++)
        {
            double a = (random.NextDouble() * 8192) - 4096;
            double b = (random.NextDouble() * 128) - 64;
            if (System.Math.Abs(b) < 0.01)
            {
                b = 1.5;
            }

            q16A[i] = FixedConvert.FromDouble(a);
            q16B[i] = FixedConvert.FromDouble(b);
            q32A[i] = (long)System.Math.Round(a * 4294967296.0);
            q32B[i] = (long)System.Math.Round(b * 4294967296.0);
        }

        Console.WriteLine("Fixed-point benchmark (" + Environment.Version + ", " + (Environment.Is64BitProcess ? "x64" : "x86") + ")");
        Console.WriteLine("operation              Q48.16 ns/op   Q32.32 ns/op");
        Report("multiply", () => MultiplyQ16(q16A, q16B), () => MultiplyQ32(q32A, q32B));
        Report("divide", () => DivideQ16(q16A, q16B), () => DivideQ32(q32A, q32B));
        Report("multiply-add (dot)", () => DotQ16(q16A, q16B), () => DotQ32(q32A, q32B));
        Report("sqrt", () => SqrtQ16(q16A), () => SqrtQ32(q32A));

        Console.WriteLine();
        Console.WriteLine("Q48.16 simulation hot paths       ns/op");
        ReportSingle("MultiplyDivide (64-bit product)", () => MultiplyDivideSmall(q16A, q16B));
        ReportSingle("MultiplyDivide (128-bit product)", () => MultiplyDivideLarge(q16A, q16B));
        ReportSingle("FixedVector2.Length", () => Length2(q16A, q16B));
        ReportSingle("FixedVector3.Length", () => Length3(q16A, q16B));
        ReportSingle("FixedVector2.MoveTowards", () => MoveTowards(q16A, q16B));
        ReportSingle("FixedMath.Sqrt (above 2^31)", () => SqrtLarge(q16A));

        // The algorithms replaced during Sprint 8, kept here so the decision can be re-measured on any machine.
        Console.WriteLine();
        Console.WriteLine("Integer kernels (current vs replaced)  ns/op");
        var wide = new ulong[Operands];
        for (int i = 0; i < Operands; i++)
        {
            wide[i] = ((ulong)random.NextInt64() << 1) ^ (ulong)random.NextInt64();
        }

        ReportSingle("sqrt64 table + Newton", () => Sqrt64(wide, bitwise: false));
        ReportSingle("sqrt64 bit-by-bit (replaced)", () => Sqrt64(wide, bitwise: true));
        ReportSingle("divide128 two-digit (Knuth D)", () => Divide128(wide, shiftSubtract: false));
        ReportSingle("divide128 shift-subtract (replaced)", () => Divide128(wide, shiftSubtract: true));
        return 0;
    }

    private static long Sqrt64(ulong[] values, bool bitwise)
    {
        long sum = 0;
        for (int i = 0; i < values.Length; i++)
        {
            sum += (long)(bitwise ? WideMath.SqrtBitwise(values[i]) : WideMath.Sqrt(values[i]));
        }

        return sum;
    }

    private static long Divide128(ulong[] values, bool shiftSubtract)
    {
        long sum = 0;
        for (int i = 0; i + 1 < values.Length; i += 2)
        {
            ulong divisor = values[i + 1] | 1;
            ulong high = values[i] % divisor;
            ulong low = values[(i + 2) & (Operands - 1)];
            ulong remainder;
            sum += (long)(shiftSubtract
                ? DivideShiftSubtract(high, low, divisor, out remainder)
                : WideMath.Divide(high, low, divisor, out remainder));
            sum ^= (long)remainder;
        }

        return sum;
    }

    /// <summary>The 64-step shift-subtract division used before Sprint 8's switch to <see cref="WideMath.Divide"/>.</summary>
    private static ulong DivideShiftSubtract(ulong high, ulong low, ulong divisor, out ulong remainder)
    {
        ulong rest = high;
        ulong quotient = 0;
        for (int bit = 63; bit >= 0; bit--)
        {
            bool carry = (rest >> 63) != 0;
            rest = (rest << 1) | ((low >> bit) & 1);
            quotient <<= 1;
            if (carry || rest >= divisor)
            {
                rest = unchecked(rest - divisor);
                quotient |= 1;
            }
        }

        remainder = rest;
        return quotient;
    }

    private static void ReportSingle(string name, Func<long> body)
    {
        body();
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-33} {1,6:F2}", name, Measure(body)));
    }

    private static long MultiplyDivideSmall(Fixed64[] a, Fixed64[] b)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sum += Fixed64.MultiplyDivide(a[i], b[i].RawValue | 1, 3 + (i & 1023)).RawValue;
        }

        return sum;
    }

    private static long MultiplyDivideLarge(Fixed64[] a, Fixed64[] b)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sum += Fixed64.MultiplyDivide(a[i], (b[i].RawValue | 1) << 24, (b[i].RawValue << 8) | 1).RawValue;
        }

        return sum;
    }

    private static long Length2(Fixed64[] a, Fixed64[] b)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sum += new FixedVector2(a[i], b[i]).Length.RawValue;
        }

        return sum;
    }

    private static long Length3(Fixed64[] a, Fixed64[] b)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sum += new FixedVector3(a[i], b[i], a[(i + 1) & (Operands - 1)]).Length.RawValue;
        }

        return sum;
    }

    private static long MoveTowards(Fixed64[] a, Fixed64[] b)
    {
        long sum = 0;
        var step = Fixed64.FromRaw(3 << 15);
        for (int i = 0; i + 1 < a.Length; i += 2)
        {
            var current = new FixedVector2(a[i], b[i]);
            var target = new FixedVector2(a[i + 1], b[i + 1]);
            sum += FixedVector2.MoveTowards(current, target, step).X.RawValue;
        }

        return sum;
    }

    private static long SqrtLarge(Fixed64[] a)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sum += FixedMath.Sqrt(Fixed64.FromRaw(Fixed64.Abs(a[i]).RawValue << 24)).RawValue;
        }

        return sum;
    }

    private static void Report(string name, Func<long> q16, Func<long> q32)
    {
        q16();
        q32();
        double a = Measure(q16);
        double b = Measure(q32);
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0,-22} {1,12:F2} {2,14:F2}", name, a, b));
    }

    private static double Measure(Func<long> body)
    {
        long sink = 0;
        var stopwatch = Stopwatch.StartNew();
        for (int round = 0; round < Rounds; round++)
        {
            sink ^= body();
        }

        stopwatch.Stop();
        GC.KeepAlive(sink);
        return stopwatch.Elapsed.TotalMilliseconds * 1e6 / ((double)Rounds * Operands);
    }

    private static long MultiplyQ16(Fixed64[] a, Fixed64[] b)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sum += (a[i] * b[i]).RawValue;
        }

        return sum;
    }

    private static long MultiplyQ32(long[] a, long[] b)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            Int128 product = (Int128)a[i] * b[i];
            sum += (long)((product + (product < 0 ? -(Int128)0x80000000 : 0x80000000)) >> 32);
        }

        return sum;
    }

    private static long DivideQ16(Fixed64[] a, Fixed64[] b)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sum += (a[i] / b[i]).RawValue;
        }

        return sum;
    }

    private static long DivideQ32(long[] a, long[] b)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sum += (long)(((Int128)a[i] << 32) / b[i]);
        }

        return sum;
    }

    private static long DotQ16(Fixed64[] a, Fixed64[] b)
    {
        long sum = 0;
        for (int i = 0; i + 1 < a.Length; i += 2)
        {
            sum += FixedVector2.Dot(new FixedVector2(a[i], a[i + 1]), new FixedVector2(b[i], b[i + 1])).RawValue;
        }

        return sum;
    }

    private static long DotQ32(long[] a, long[] b)
    {
        long sum = 0;
        for (int i = 0; i + 1 < a.Length; i += 2)
        {
            Int128 dot = ((Int128)a[i] * b[i]) + ((Int128)a[i + 1] * b[i + 1]);
            sum += (long)(dot >> 32);
        }

        return sum;
    }

    private static long SqrtQ16(Fixed64[] a)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sum += FixedMath.Sqrt(Fixed64.Abs(a[i])).RawValue;
        }

        return sum;
    }

    private static long SqrtQ32(long[] a)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            UInt128 value = (UInt128)(ulong)System.Math.Abs(a[i]) << 32;
            sum += (long)IntegerSqrt(value);
        }

        return sum;
    }

    private static ulong IntegerSqrt(UInt128 value)
    {
        if (value == 0)
        {
            return 0;
        }

        UInt128 x = (UInt128)System.Math.Sqrt((double)value);
        while (x * x > value)
        {
            x--;
        }

        while ((x + 1) * (x + 1) <= value)
        {
            x++;
        }

        return (ulong)x;
    }
}
