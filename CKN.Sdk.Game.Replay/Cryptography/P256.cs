using System;
using System.Globalization;
using System.Numerics;

namespace CKN.Sdk.Game.Replay.Cryptography
{
    /// <summary>
    /// Portable ECDSA verification on NIST P-256 (secp256r1) with SHA-256 digests, written against
    /// <see cref="BigInteger"/> only. It exists because <c>ECDsa</c> is not available on every Unity scripting backend,
    /// while replay signatures must be checkable on every client. Signing stays on the server with the platform
    /// implementation (<see cref="ReplaySignature.Sign"/>).
    /// </summary>
    /// <remarks>
    /// Verification handles only public data, so it does not need to be constant-time. Inputs are validated completely:
    /// the public key must be an uncompressed SEC1 point on the curve, r and s must lie in [1, n − 1]. Curve constants are
    /// from FIPS 186-4 D.1.2.3 / SEC 2 §2.4.2. Points use Jacobian coordinates with the a = −3 doubling formula and
    /// Shamir's trick for u1·G + u2·Q.
    /// </remarks>
    public static class P256
    {
        /// <summary>Length of an uncompressed SEC1 public key: 0x04 ‖ X ‖ Y.</summary>
        public const int PublicKeyLength = 65;

        /// <summary>Length of an IEEE P1363 signature: r ‖ s.</summary>
        public const int SignatureLength = 64;

        /// <summary>Length of a SHA-256 digest.</summary>
        public const int DigestLength = 32;

        private static readonly BigInteger P = Hex("FFFFFFFF00000001000000000000000000000000FFFFFFFFFFFFFFFFFFFFFFFF");
        private static readonly BigInteger B = Hex("5AC635D8AA3A93E7B3EBBD55769886BC651D06B0CC53B0F63BCE3C3E27D2604B");
        private static readonly BigInteger N = Hex("FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632551");
        private static readonly BigInteger Gx = Hex("6B17D1F2E12C4247F8BCE6E563A440F277037D812DEB33A0F4A13945D898C296");
        private static readonly BigInteger Gy = Hex("4FE342E2FE1A7F9B8EE7EB4A7C0F9E162BCE33576B315ECECBB6406837BF51F5");

        /// <summary>True when <paramref name="publicKey"/> is an uncompressed SEC1 encoding of a point on P-256.</summary>
        public static bool IsValidPublicKey(ReadOnlySpan<byte> publicKey) =>
            TryParsePublicKey(publicKey, out _, out _);

        /// <summary>Verifies an ECDSA P-256 signature over a SHA-256 digest.</summary>
        /// <param name="publicKey">Uncompressed SEC1 public key (65 bytes).</param>
        /// <param name="digest">SHA-256 digest of the signed data (32 bytes).</param>
        /// <param name="signature">IEEE P1363 signature r ‖ s (64 bytes).</param>
        /// <returns>True only for a valid signature; malformed input returns false.</returns>
        public static bool Verify(ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> digest, ReadOnlySpan<byte> signature)
        {
            if (digest.Length != DigestLength || signature.Length != SignatureLength)
            {
                return false;
            }

            if (!TryParsePublicKey(publicKey, out BigInteger qx, out BigInteger qy))
            {
                return false;
            }

            BigInteger r = FromBigEndian(signature.Slice(0, 32));
            BigInteger s = FromBigEndian(signature.Slice(32, 32));
            if (r.IsZero || r >= N || s.IsZero || s >= N)
            {
                return false;
            }

            BigInteger e = FromBigEndian(digest);
            BigInteger w = BigInteger.ModPow(s, N - 2, N);
            BigInteger u1 = e * w % N;
            BigInteger u2 = r * w % N;

            JacobianPoint result = MultiplyAdd(u1, new JacobianPoint(Gx, Gy, BigInteger.One), u2, new JacobianPoint(qx, qy, BigInteger.One));
            if (result.IsInfinity)
            {
                return false;
            }

            BigInteger zInverse = BigInteger.ModPow(result.Z, P - 2, P);
            BigInteger x = result.X * (zInverse * zInverse % P) % P;
            return x % N == r;
        }

        private static bool TryParsePublicKey(ReadOnlySpan<byte> publicKey, out BigInteger x, out BigInteger y)
        {
            x = BigInteger.Zero;
            y = BigInteger.Zero;
            if (publicKey.Length != PublicKeyLength || publicKey[0] != 0x04)
            {
                return false;
            }

            x = FromBigEndian(publicKey.Slice(1, 32));
            y = FromBigEndian(publicKey.Slice(33, 32));
            if (x >= P || y >= P)
            {
                return false;
            }

            // y² = x³ − 3x + b (mod p)
            BigInteger left = y * y % P;
            BigInteger right = Mod((x * x % P * x) - (3 * x) + B);
            return left == right;
        }

        private static JacobianPoint MultiplyAdd(BigInteger u1, JacobianPoint g, BigInteger u2, JacobianPoint q)
        {
            JacobianPoint sum = Add(g, q);
            JacobianPoint result = JacobianPoint.Infinity;
            for (int bit = 255; bit >= 0; bit--)
            {
                result = Double(result);
                bool b1 = !(u1 >> bit).IsEven;
                bool b2 = !(u2 >> bit).IsEven;
                if (b1 && b2)
                {
                    result = Add(result, sum);
                }
                else if (b1)
                {
                    result = Add(result, g);
                }
                else if (b2)
                {
                    result = Add(result, q);
                }
            }

            return result;
        }

        // dbl-2001-b (a = −3): http://hyperelliptic.org/EFD/g1p/auto-shortw-jacobian-3.html
        private static JacobianPoint Double(JacobianPoint point)
        {
            if (point.IsInfinity || point.Y.IsZero)
            {
                return JacobianPoint.Infinity;
            }

            BigInteger delta = point.Z * point.Z % P;
            BigInteger gamma = point.Y * point.Y % P;
            BigInteger beta = point.X * gamma % P;
            BigInteger alpha = 3 * Mod(point.X - delta) * (point.X + delta) % P;
            BigInteger x3 = Mod((alpha * alpha) - (8 * beta));
            BigInteger z3 = Mod(((point.Y + point.Z) * (point.Y + point.Z)) - gamma - delta);
            BigInteger y3 = Mod((alpha * Mod((4 * beta) - x3)) - (8 * (gamma * gamma % P)));
            return new JacobianPoint(x3, y3, z3);
        }

        // add-2007-bl: http://hyperelliptic.org/EFD/g1p/auto-shortw-jacobian-3.html
        private static JacobianPoint Add(JacobianPoint p1, JacobianPoint p2)
        {
            if (p1.IsInfinity)
            {
                return p2;
            }

            if (p2.IsInfinity)
            {
                return p1;
            }

            BigInteger z1z1 = p1.Z * p1.Z % P;
            BigInteger z2z2 = p2.Z * p2.Z % P;
            BigInteger u1 = p1.X * z2z2 % P;
            BigInteger u2 = p2.X * z1z1 % P;
            BigInteger s1 = p1.Y * p2.Z % P * z2z2 % P;
            BigInteger s2 = p2.Y * p1.Z % P * z1z1 % P;
            BigInteger h = Mod(u2 - u1);
            BigInteger rr = Mod(2 * (s2 - s1));
            if (h.IsZero)
            {
                return rr.IsZero ? Double(p1) : JacobianPoint.Infinity;
            }

            BigInteger i = 4 * h * h % P;
            BigInteger j = h * i % P;
            BigInteger v = u1 * i % P;
            BigInteger x3 = Mod((rr * rr) - j - (2 * v));
            BigInteger y3 = Mod((rr * Mod(v - x3)) - (2 * s1 * j));
            BigInteger z3 = Mod((((p1.Z + p2.Z) * (p1.Z + p2.Z)) - z1z1 - z2z2) % P * h);
            return new JacobianPoint(x3, y3, z3);
        }

        private static BigInteger Mod(BigInteger value)
        {
            BigInteger result = value % P;
            return result.Sign < 0 ? result + P : result;
        }

        private static BigInteger FromBigEndian(ReadOnlySpan<byte> bytes) => new BigInteger(bytes, isUnsigned: true, isBigEndian: true);

        private static BigInteger Hex(string value) => BigInteger.Parse("0" + value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

        private readonly struct JacobianPoint
        {
            public JacobianPoint(BigInteger x, BigInteger y, BigInteger z)
            {
                X = x;
                Y = y;
                Z = z;
            }

            public static JacobianPoint Infinity => new JacobianPoint(BigInteger.One, BigInteger.One, BigInteger.Zero);

            public BigInteger X { get; }

            public BigInteger Y { get; }

            public BigInteger Z { get; }

            public bool IsInfinity => Z.IsZero;
        }
    }
}
