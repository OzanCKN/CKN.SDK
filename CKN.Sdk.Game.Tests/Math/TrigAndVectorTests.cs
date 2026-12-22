using System.Numerics;
using CKN.Sdk.Game.Math;

namespace CKN.Sdk.Game.Tests.Math;

public class TrigAndVectorTests
{
    private const double UnitsToRadians = 2 * System.Math.PI / 65536;

    [Fact]
    public void Sine_and_cosine_are_within_two_lsb_for_every_angle()
    {
        long worst = 0;
        for (int units = 0; units < FixedAngle.UnitsPerTurn; units++)
        {
            var angle = new FixedAngle(units);
            long expectedSin = (long)System.Math.Round(System.Math.Sin(units * UnitsToRadians) * 65536);
            long expectedCos = (long)System.Math.Round(System.Math.Cos(units * UnitsToRadians) * 65536);
            worst = System.Math.Max(worst, System.Math.Abs(FixedMath.Sin(angle).RawValue - expectedSin));
            worst = System.Math.Max(worst, System.Math.Abs(FixedMath.Cos(angle).RawValue - expectedCos));
            Assert.Equal(FixedMath.Sin(angle), angle.Sin());
            Assert.Equal(FixedMath.Cos(angle), angle.Cos());
        }

        Assert.True(worst <= 2, "worst error " + worst);
        Assert.Equal(Fixed64.Zero, FixedMath.Sin(FixedAngle.Zero));
        Assert.Equal(Fixed64.One, FixedMath.Sin(FixedAngle.QuarterTurn));
        Assert.Equal(Fixed64.MinusOne, FixedMath.Cos(FixedAngle.HalfTurn));
    }

    [Fact]
    public void Radian_overloads_agree_with_binary_angles()
    {
        var random = new System.Random(5001);
        for (int i = 0; i < 5000; i++)
        {
            double radians = (random.NextDouble() * 40) - 20;
            Fixed64 fixedRadians = FixedConvert.FromDouble(radians);
            Assert.InRange(FixedMath.Sin(fixedRadians).RawValue - (System.Math.Sin(radians) * 65536), -6, 6);
            Assert.InRange(FixedMath.Cos(fixedRadians).RawValue - (System.Math.Cos(radians) * 65536), -6, 6);
        }
    }

    [Fact]
    public void Atan2_is_within_one_unit_for_random_vectors_of_every_magnitude()
    {
        var random = new System.Random(5002);
        for (int i = 0; i < 100000; i++)
        {
            int shift = random.Next(0, 62);
            long x = random.NextInt64(long.MinValue, long.MaxValue) >> shift;
            long y = random.NextInt64(long.MinValue, long.MaxValue) >> shift;
            if (x == 0 && y == 0)
            {
                continue;
            }

            double expected = System.Math.Atan2(y, x) / UnitsToRadians;
            int actual = FixedMath.Atan2(Fixed64.FromRaw(y), Fixed64.FromRaw(x)).Units;
            double delta = actual - expected;
            delta -= 65536 * System.Math.Round(delta / 65536);
            Assert.True(System.Math.Abs(delta) <= 1.0, $"x={x} y={y} expected={expected} actual={actual}");

            double radians = FixedConvert.ToDouble(FixedMath.Atan2Radians(Fixed64.FromRaw(y), Fixed64.FromRaw(x)));
            double radianDelta = radians - System.Math.Atan2(y, x);
            radianDelta -= 2 * System.Math.PI * System.Math.Round(radianDelta / (2 * System.Math.PI));
            Assert.InRange(radianDelta, -0.0002, 0.0002);
            Assert.InRange(radians, -System.Math.PI - 0.0001, System.Math.PI + 0.0001);
        }

        Assert.Equal(0, FixedMath.Atan2(Fixed64.Zero, Fixed64.Zero).Units);
        Assert.Equal(FixedAngle.QuarterTurn, FixedMath.Atan2(Fixed64.One, Fixed64.Zero));
        Assert.Equal(FixedAngle.HalfTurn, FixedMath.Atan2(Fixed64.Zero, Fixed64.MinusOne));
        Assert.Equal(FixedAngle.ThreeQuarterTurn, FixedMath.Atan2(Fixed64.MinValue, Fixed64.Zero));
        Assert.Equal(FixedAngle.HalfTurn, FixedMath.Atan2(Fixed64.Zero, Fixed64.MinValue));
    }

    [Fact]
    public void Square_root_is_correctly_rounded()
    {
        var random = new System.Random(5003);
        for (int i = 0; i < 100000; i++)
        {
            long raw = System.Math.Abs(Oracle.RandomRaw(random));
            if (raw < 0)
            {
                continue;
            }

            Assert.Equal((long)Oracle.SqrtRounded((BigInteger)raw << 16), FixedMath.Sqrt(Fixed64.FromRaw(raw)).RawValue);
            long integer = random.NextInt64(0, long.MaxValue);
            Assert.Equal((long)Oracle.IntegerSqrt(integer), FixedMath.IntegerSqrt(integer));
        }

        Assert.Equal(Fixed64.Zero, FixedMath.Sqrt(Fixed64.MinusOne));
        Assert.Equal((Fixed64)3, FixedMath.Sqrt(9));
        Assert.Equal(0L, FixedMath.IntegerSqrt(-5));
        Assert.Equal((long)Oracle.SqrtRounded((BigInteger)long.MaxValue << 16), FixedMath.Sqrt(Fixed64.MaxValue).RawValue);
    }

    [Fact]
    public void Binary_angles_wrap_and_convert()
    {
        Assert.Equal(FixedAngle.QuarterTurn, FixedAngle.FromDegrees(90));
        Assert.Equal(FixedAngle.ThreeQuarterTurn, FixedAngle.FromDegrees(-90));
        Assert.Equal(FixedAngle.Zero, FixedAngle.FromDegrees(360));
        Assert.Equal(FixedAngle.HalfTurn, FixedAngle.FromDegrees(Fixed64.FromInt(180)));
        Assert.Equal(FixedAngle.QuarterTurn, FixedAngle.FromRadians(Fixed64.HalfPi));
        Assert.Equal(FixedAngle.Zero, FixedAngle.ThreeQuarterTurn + FixedAngle.QuarterTurn);
        Assert.Equal(FixedAngle.ThreeQuarterTurn, FixedAngle.Zero - FixedAngle.QuarterTurn);
        Assert.Equal(FixedAngle.ThreeQuarterTurn, -FixedAngle.QuarterTurn);
        Assert.Equal(-16, FixedAngle.DeltaUnits(new FixedAngle(10), new FixedAngle(65530)));
        Assert.Equal(16, FixedAngle.DeltaUnits(new FixedAngle(65530), new FixedAngle(10)));
        Assert.Equal(-16384, FixedAngle.ThreeQuarterTurn.SignedUnits);
        Assert.Equal(new FixedAngle(65530 + 6 - 65536), new FixedAngle(65530).RotateTowards(new FixedAngle(10), 6));
        Assert.Equal(new FixedAngle(10), new FixedAngle(65530).RotateTowards(new FixedAngle(10), 100));
        Assert.Equal(Fixed64.FromInt(90), FixedAngle.QuarterTurn.ToDegrees());
        Assert.InRange(FixedConvert.ToDouble(FixedAngle.HalfTurn.ToRadians()) - System.Math.PI, -0.0001, 0.0001);
        Assert.InRange(FixedConvert.ToDouble(FixedAngle.ThreeQuarterTurn.ToSignedRadians()) + (System.Math.PI / 2), -0.0001, 0.0001);
        Assert.True(FixedAngle.QuarterTurn > FixedAngle.Zero && FixedAngle.Zero < FixedAngle.QuarterTurn);
        Assert.True(FixedAngle.QuarterTurn >= FixedAngle.QuarterTurn && FixedAngle.Zero <= FixedAngle.QuarterTurn);
        Assert.True(FixedAngle.QuarterTurn != FixedAngle.HalfTurn);
        Assert.True(FixedAngle.HalfTurn.CompareTo(FixedAngle.QuarterTurn) > 0);
        Assert.True(FixedAngle.QuarterTurn.Equals((object)new FixedAngle(16384)));
        Assert.Equal(FixedAngle.QuarterTurn.GetHashCode(), new FixedAngle(16384).GetHashCode());
        Assert.False(string.IsNullOrEmpty(FixedAngle.QuarterTurn.ToString()));
    }

    [Fact]
    public void Vector_length_and_distance_are_exact_without_overflow()
    {
        var random = new System.Random(5004);
        for (int i = 0; i < 50000; i++)
        {
            long x = Oracle.RandomRaw(random) >> 2;
            long y = Oracle.RandomRaw(random) >> 2;
            var vector = new FixedVector2(Fixed64.FromRaw(x), Fixed64.FromRaw(y));
            BigInteger squared = ((BigInteger)x * x) + ((BigInteger)y * y);
            long expected = (long)Oracle.SqrtRounded(squared);
            Assert.InRange(vector.Length.RawValue - expected, -1, 1);

            long range = System.Math.Abs(Oracle.RandomRaw(random) >> 1);
            bool within = squared <= (BigInteger)range * range;
            Assert.Equal(within, FixedVector2.IsWithinDistance(FixedVector2.Zero, vector, Fixed64.FromRaw(range)));
        }

        var a = new FixedVector2(3, 4);
        Assert.Equal((Fixed64)5, a.Length);
        Assert.Equal((Fixed64)25, a.LengthSquared);
        Assert.Equal((Fixed64)5, FixedVector2.Distance(FixedVector2.Zero, a));
        Assert.Equal((Fixed64)25, FixedVector2.DistanceSquared(FixedVector2.Zero, a));
        Assert.Equal((Fixed64)11, FixedVector2.Dot(a, new FixedVector2(1, 2)));
        Assert.Equal((Fixed64)2, FixedVector2.Cross(a, new FixedVector2(1, 2)));
        Assert.True(FixedVector2.IsWithinDistance(FixedVector2.Zero, a, 5));
        Assert.False(FixedVector2.IsWithinDistance(FixedVector2.Zero, a, Fixed64.FromRaw((5 << 16) - 1)));
    }

    [Fact]
    public void Vector_operations()
    {
        var a = new FixedVector2(3, 4);
        var b = new FixedVector2(-1, 2);
        Assert.Equal(new FixedVector2(2, 6), a + b);
        Assert.Equal(new FixedVector2(4, 2), a - b);
        Assert.Equal(new FixedVector2(-3, -4), -a);
        Assert.Equal(new FixedVector2(6, 8), a * 2);
        Assert.Equal(new FixedVector2(6, 8), a * (Fixed64)2);
        Assert.Equal(new FixedVector2(6, 8), (Fixed64)2 * a);
        Assert.Equal(new FixedVector2(Fixed64.FromFraction(3, 2), 2), a / 2);
        Assert.Equal(new FixedVector2(Fixed64.FromFraction(3, 2), 2), a / (Fixed64)2);
        Assert.Equal(new FixedVector2(1, 3), FixedVector2.Lerp(new FixedVector2(0, 2), new FixedVector2(2, 4), Fixed64.Half));
        Assert.Equal(new FixedVector2(Fixed64.FromFraction(3, 5), Fixed64.FromFraction(4, 5)), FixedVector2.MoveTowards(FixedVector2.Zero, a, 1));
        Assert.Equal(a, FixedVector2.MoveTowards(FixedVector2.Zero, a, 10));
        Assert.Equal(new FixedVector2(-1, 2), FixedVector2.Min(a, b));
        Assert.Equal(new FixedVector2(3, 4), FixedVector2.Max(a, b));
        Assert.InRange(a.Normalized().Length.RawValue - 65536, -2, 2);
        Assert.Equal(FixedVector2.Zero, FixedVector2.Zero.Normalized());
        Assert.InRange(a.ClampLength(1).Length.RawValue - 65536, -2, 2);
        Assert.Equal(a, a.ClampLength(10));
        Assert.Equal(new FixedVector2(-4, 3), a.PerpendicularLeft());
        Assert.Equal(new FixedVector2(4, -3), a.PerpendicularRight());
        Assert.Equal(new FixedVector2(-4, 3), a.Rotate(FixedAngle.QuarterTurn));
        Assert.Equal(FixedAngle.QuarterTurn, FixedVector2.UnitY.ToAngle());
        Assert.Equal(FixedVector2.UnitX, FixedVector2.FromAngle(FixedAngle.Zero));
        Assert.Equal(new FixedVector2(0, 2), FixedVector2.FromAngle(FixedAngle.QuarterTurn, 2));
        Assert.True(a != b && a == new FixedVector2(3, 4));
        Assert.True(a.Equals((object)new FixedVector2(3, 4)));
        Assert.Equal(a.GetHashCode(), new FixedVector2(3, 4).GetHashCode());
        Assert.Contains("3", a.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Vector3_operations()
    {
        var a = new FixedVector3(2, 3, 6);
        Assert.Equal((Fixed64)7, a.Length);
        Assert.Equal((Fixed64)49, a.LengthSquared);
        Assert.Equal(new FixedVector2(2, 3), a.Ground);
        Assert.Equal(a, new FixedVector3(new FixedVector2(2, 3), 6));
        Assert.Equal(new FixedVector3(3, 3, 6), a + new FixedVector3(1, 0, 0));
        Assert.Equal(new FixedVector3(1, 3, 6), a - new FixedVector3(1, 0, 0));
        Assert.Equal(new FixedVector3(-2, -3, -6), -a);
        Assert.Equal(new FixedVector3(4, 6, 12), a * (Fixed64)2);
        Assert.Equal(new FixedVector3(4, 6, 12), (Fixed64)2 * a);
        Assert.Equal(new FixedVector3(1, Fixed64.FromFraction(3, 2), 3), a / (Fixed64)2);
        Assert.Equal((Fixed64)2, FixedVector3.Dot(a, new FixedVector3(1, 0, 0)));
        Assert.Equal(new FixedVector3(0, 0, 1), FixedVector3.Cross(new FixedVector3(1, 0, 0), new FixedVector3(0, 1, 0)));
        Assert.Equal(new FixedVector3(1, Fixed64.FromFraction(3, 2), 3), FixedVector3.Lerp(FixedVector3.Zero, a, Fixed64.Half));
        Assert.Equal((Fixed64)7, FixedVector3.Distance(FixedVector3.Zero, a));
        Assert.InRange(a.Normalized().Length.RawValue - 65536, -2, 2);
        Assert.True(a == new FixedVector3(2, 3, 6) && a != FixedVector3.Zero);
        Assert.True(a.Equals((object)new FixedVector3(2, 3, 6)));
        Assert.Equal(a.GetHashCode(), new FixedVector3(2, 3, 6).GetHashCode());
        Assert.False(string.IsNullOrEmpty(a.ToString()));

        var random = new System.Random(5005);
        for (int i = 0; i < 20000; i++)
        {
            long x = Oracle.RandomRaw(random) >> 3;
            long y = Oracle.RandomRaw(random) >> 3;
            long z = Oracle.RandomRaw(random) >> 3;
            BigInteger squared = ((BigInteger)x * x) + ((BigInteger)y * y) + ((BigInteger)z * z);
            long expected = (long)Oracle.SqrtRounded(squared);
            Assert.InRange(new FixedVector3(Fixed64.FromRaw(x), Fixed64.FromRaw(y), Fixed64.FromRaw(z)).Length.RawValue - expected, -1, 1);
        }
    }

    [Fact]
    public void Geometry_segments_and_polylines()
    {
        var origin = FixedVector2.Zero;
        var east = new FixedVector2(10, 0);
        Assert.Equal(new FixedVector2(4, 0), FixedGeometry.ClosestPointOnSegment(new FixedVector2(4, 3), origin, east, out Fixed64 t));
        Assert.Equal(Fixed64.FromFraction(2, 5), t);
        Assert.Equal(east, FixedGeometry.ClosestPointOnSegment(new FixedVector2(20, 3), origin, east, out t));
        Assert.Equal(Fixed64.One, t);
        Assert.Equal(origin, FixedGeometry.ClosestPointOnSegment(new FixedVector2(4, 3), origin, origin, out t));
        Assert.Equal((Fixed64)3, FixedGeometry.DistanceToSegment(new FixedVector2(4, 3), origin, east));
        Assert.Equal(1, FixedGeometry.Orientation(origin, east, new FixedVector2(5, 5)));
        Assert.Equal(-1, FixedGeometry.Orientation(origin, east, new FixedVector2(5, -5)));
        Assert.Equal(0, FixedGeometry.Orientation(origin, east, new FixedVector2(20, 0)));

        Assert.True(FixedGeometry.SegmentsIntersect(origin, east, new FixedVector2(5, -5), new FixedVector2(5, 5)));
        Assert.True(FixedGeometry.SegmentsIntersect(origin, east, new FixedVector2(10, 0), new FixedVector2(10, 5)));
        Assert.True(FixedGeometry.SegmentsIntersect(origin, east, new FixedVector2(5, 0), new FixedVector2(15, 0)));
        Assert.False(FixedGeometry.SegmentsIntersect(origin, east, new FixedVector2(11, 0), new FixedVector2(15, 0)));
        Assert.False(FixedGeometry.SegmentsIntersect(origin, east, new FixedVector2(0, 1), new FixedVector2(10, 1)));
        Assert.False(FixedGeometry.SegmentsIntersect(origin, east, new FixedVector2(5, 1), new FixedVector2(5, 5)));

        FixedVector2[] line = { origin, new FixedVector2(10, 0), new FixedVector2(10, 10) };
        Assert.Equal((Fixed64)20, FixedGeometry.PolylineLength(line));
        Assert.Equal(Fixed64.Zero, FixedGeometry.PolylineLength(ReadOnlySpan<FixedVector2>.Empty));
        Assert.Equal(new FixedVector2(10, 5), FixedGeometry.PointAlongPolyline(line, 15));
        Assert.Equal(origin, FixedGeometry.PointAlongPolyline(line, -3));
        Assert.Equal(new FixedVector2(10, 10), FixedGeometry.PointAlongPolyline(line, 100));
        Assert.Equal(new FixedVector2(10, 4), FixedGeometry.ClosestPointOnPolyline(line, new FixedVector2(14, 4), out int segment, out t));
        Assert.Equal(1, segment);
        Assert.Equal(Fixed64.FromFraction(2, 5), t);
    }

    [Fact]
    public void Rectangles()
    {
        var rect = new FixedRect(new FixedVector2(4, 6), new FixedVector2(0, 2));
        Assert.Equal(new FixedVector2(0, 2), rect.Min);
        Assert.Equal(new FixedVector2(4, 6), rect.Max);
        Assert.Equal((Fixed64)4, rect.Width);
        Assert.Equal((Fixed64)4, rect.Height);
        Assert.Equal(new FixedVector2(2, 4), rect.Center);
        Assert.Equal(rect, FixedRect.FromCenter(new FixedVector2(2, 4), 2, 2));
        Assert.True(rect.Contains(new FixedVector2(4, 6)));
        Assert.False(rect.Contains(new FixedVector2(5, 6)));
        Assert.True(rect.Intersects(new FixedRect(new FixedVector2(4, 6), new FixedVector2(9, 9))));
        Assert.False(rect.Intersects(new FixedRect(new FixedVector2(5, 6), new FixedVector2(9, 9))));
        Assert.Equal(new FixedVector2(4, 2), rect.ClampPoint(new FixedVector2(10, -10)));
        Assert.Equal(new FixedRect(new FixedVector2(-1, 1), new FixedVector2(5, 7)), rect.Expand(1));
        Assert.True(rect == FixedRect.FromCenter(new FixedVector2(2, 4), 2, 2) && rect != rect.Expand(1));
        Assert.True(rect.Equals((object)FixedRect.FromCenter(new FixedVector2(2, 4), 2, 2)));
        Assert.Equal(rect.GetHashCode(), FixedRect.FromCenter(new FixedVector2(2, 4), 2, 2).GetHashCode());
        Assert.False(string.IsNullOrEmpty(rect.ToString()));
    }

    [Fact]
    public void Float_conversion_is_for_presentation_and_saturates()
    {
        Assert.Equal(1.5, FixedConvert.ToDouble(Fixed64.FromFraction(3, 2)));
        Assert.Equal(1.5f, FixedConvert.ToSingle(Fixed64.FromFraction(3, 2)));
        Assert.Equal(98304L, FixedConvert.FromDouble(1.5).RawValue);
        Assert.Equal(98304L, FixedConvert.FromSingle(1.5f).RawValue);
        Assert.Equal(-2L, FixedConvert.FromDouble(-1.5 / 65536).RawValue);
        Assert.Equal(Fixed64.Zero, FixedConvert.FromDouble(double.NaN));
        Assert.Equal(Fixed64.MaxValue, FixedConvert.FromDouble(1e300));
        Assert.Equal(Fixed64.MinValue, FixedConvert.FromDouble(-1e300));
        Assert.Equal(Fixed64.MaxValue, FixedConvert.FromDouble(double.PositiveInfinity));
    }
}
