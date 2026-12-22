using System;

namespace CKN.Sdk.Game.Math
{
    /// <summary>
    /// Deterministic 2D geometry on <see cref="FixedVector2"/>: segments, polylines (front lines are polylines) and exact
    /// orientation tests.
    /// </summary>
    public static class FixedGeometry
    {
        /// <summary>The point on segment [<paramref name="start"/>, <paramref name="end"/>] closest to <paramref name="point"/>.</summary>
        /// <param name="point">Query point.</param>
        /// <param name="start">Segment start.</param>
        /// <param name="end">Segment end.</param>
        /// <param name="t">Position on the segment: 0 at <paramref name="start"/>, 1 at <paramref name="end"/>.</param>
        public static FixedVector2 ClosestPointOnSegment(FixedVector2 point, FixedVector2 start, FixedVector2 end, out Fixed64 t)
        {
            FixedVector2 direction = end - start;
            Fixed64 lengthSquared = direction.LengthSquared;
            if (lengthSquared.IsZero)
            {
                t = Fixed64.Zero;
                return start;
            }

            // Project with a single rounding step (direction · dot / |direction|², 128-bit intermediate) so points that lie
            // exactly on the segment come back exactly; going through a rounded t first loses up to |direction| LSBs.
            Fixed64 dot = FixedVector2.Dot(point - start, direction);
            if (dot <= Fixed64.Zero)
            {
                t = Fixed64.Zero;
                return start;
            }

            if (dot >= lengthSquared)
            {
                t = Fixed64.One;
                return end;
            }

            t = Fixed64.MultiplyDivide(Fixed64.One, dot.RawValue, lengthSquared.RawValue);
            return new FixedVector2(
                start.X + Fixed64.MultiplyDivide(direction.X, dot.RawValue, lengthSquared.RawValue),
                start.Y + Fixed64.MultiplyDivide(direction.Y, dot.RawValue, lengthSquared.RawValue));
        }

        /// <summary>Distance from <paramref name="point"/> to the segment [<paramref name="start"/>, <paramref name="end"/>].</summary>
        public static Fixed64 DistanceToSegment(FixedVector2 point, FixedVector2 start, FixedVector2 end) =>
            FixedVector2.Distance(point, ClosestPointOnSegment(point, start, end, out _));

        /// <summary>
        /// Exact orientation of the triangle (<paramref name="a"/>, <paramref name="b"/>, <paramref name="c"/>):
        /// 1 counter-clockwise, −1 clockwise, 0 collinear. Uses 128-bit products, so it never overflows or rounds.
        /// </summary>
        public static int Orientation(FixedVector2 a, FixedVector2 b, FixedVector2 c)
        {
            long abx = unchecked(b.X.RawValue - a.X.RawValue);
            long aby = unchecked(b.Y.RawValue - a.Y.RawValue);
            long acx = unchecked(c.X.RawValue - a.X.RawValue);
            long acy = unchecked(c.Y.RawValue - a.Y.RawValue);
            long leftHigh = WideMath.MultiplySigned(abx, acy, out ulong leftLow);
            long rightHigh = WideMath.MultiplySigned(aby, acx, out ulong rightLow);
            return WideMath.CompareSigned(leftHigh, leftLow, rightHigh, rightLow);
        }

        /// <summary><see langword="true"/> when the closed segments [<paramref name="a1"/>, <paramref name="a2"/>] and [<paramref name="b1"/>, <paramref name="b2"/>] share at least one point.</summary>
        public static bool SegmentsIntersect(FixedVector2 a1, FixedVector2 a2, FixedVector2 b1, FixedVector2 b2)
        {
            int o1 = Orientation(a1, a2, b1);
            int o2 = Orientation(a1, a2, b2);
            int o3 = Orientation(b1, b2, a1);
            int o4 = Orientation(b1, b2, a2);

            // General case: each segment's endpoints lie on different sides of (or one on) the other segment's line.
            if (o1 != o2 && o3 != o4)
            {
                return true;
            }

            // Collinear cases: an endpoint lies on the other segment.
            return (o1 == 0 && OnSegment(a1, b1, a2)) ||
                   (o2 == 0 && OnSegment(a1, b2, a2)) ||
                   (o3 == 0 && OnSegment(b1, a1, b2)) ||
                   (o4 == 0 && OnSegment(b1, a2, b2));
        }

        /// <summary>Total length of a polyline.</summary>
        public static Fixed64 PolylineLength(ReadOnlySpan<FixedVector2> points)
        {
            Fixed64 total = Fixed64.Zero;
            for (int i = 1; i < points.Length; i++)
            {
                total += FixedVector2.Distance(points[i - 1], points[i]);
            }

            return total;
        }

        /// <summary>The point on a polyline closest to <paramref name="point"/>; ties go to the earlier segment.</summary>
        /// <param name="points">Polyline vertices; at least one.</param>
        /// <param name="point">Query point.</param>
        /// <param name="segmentIndex">Index of the segment that contains the result (0 for a single vertex).</param>
        /// <param name="t">Position on that segment, 0 … 1.</param>
        /// <exception cref="ArgumentException"><paramref name="points"/> is empty.</exception>
        public static FixedVector2 ClosestPointOnPolyline(ReadOnlySpan<FixedVector2> points, FixedVector2 point, out int segmentIndex, out Fixed64 t)
        {
            if (points.IsEmpty)
            {
                throw new ArgumentException("A polyline needs at least one point.", nameof(points));
            }

            segmentIndex = 0;
            t = Fixed64.Zero;
            if (points.Length == 1)
            {
                return points[0];
            }

            FixedVector2 best = points[0];
            Fixed64 bestDistance = Fixed64.MaxValue;
            for (int i = 0; i < points.Length - 1; i++)
            {
                FixedVector2 candidate = ClosestPointOnSegment(point, points[i], points[i + 1], out Fixed64 candidateT);
                Fixed64 distance = FixedVector2.Distance(point, candidate);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                    segmentIndex = i;
                    t = candidateT;
                }
            }

            return best;
        }

        /// <summary>The point at <paramref name="distance"/> along a polyline, clamped to its ends.</summary>
        /// <exception cref="ArgumentException"><paramref name="points"/> is empty.</exception>
        public static FixedVector2 PointAlongPolyline(ReadOnlySpan<FixedVector2> points, Fixed64 distance)
        {
            if (points.IsEmpty)
            {
                throw new ArgumentException("A polyline needs at least one point.", nameof(points));
            }

            if (distance <= Fixed64.Zero || points.Length == 1)
            {
                return points[0];
            }

            Fixed64 remaining = distance;
            for (int i = 1; i < points.Length; i++)
            {
                Fixed64 segment = FixedVector2.Distance(points[i - 1], points[i]);
                if (remaining <= segment)
                {
                    return segment.IsZero
                        ? points[i]
                        : FixedVector2.Lerp(points[i - 1], points[i], remaining / segment);
                }

                remaining -= segment;
            }

            return points[points.Length - 1];
        }

        // Collinear case: q lies within the bounding box of p and r.
        private static bool OnSegment(FixedVector2 p, FixedVector2 q, FixedVector2 r) =>
            q.X <= Fixed64.Max(p.X, r.X) && q.X >= Fixed64.Min(p.X, r.X) &&
            q.Y <= Fixed64.Max(p.Y, r.Y) && q.Y >= Fixed64.Min(p.Y, r.Y);
    }
}
