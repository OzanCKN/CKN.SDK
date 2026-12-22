using System.Security.Cryptography;
using System.Text;
using CKN.Sdk.Game.Replay.Cryptography;

namespace CKN.Sdk.Game.Tests.Replay;

public class P256Tests
{
    // RFC 6979 appendix A.2.5: P-256 key pair and deterministic signatures with SHA-256.
    private const string PublicX = "60FED4BA255A9D31C961EB74C6356D68C049B8923B61FA6CE669622E60F29FB6";
    private const string PublicY = "7903FE1008B8BC99A41AE9E95628BC64F2F1B20C2D7E9F5177A3C294D4462299";

    public static IEnumerable<object[]> Rfc6979Vectors()
    {
        yield return new object[] { "sample", "EFD48B2AACB6A8FD1140DD9CD45E81D69D2C877B56AAF991C34D0EA84EAF3716", "F7CB1C942D657C41D436C7A1B6E29F65F3E900DBB9AFF4064DC4AB2F843ACDA8" };
        yield return new object[] { "test", "F1ABB023518351CD71D881567B1EA663ED3EFCF6C5132B354F28D3B0B7D38367", "019F4113742A2B14BD25926B49C649155F267E60D3814B4C0CC84250E46F0083" };
    }

    [Theory]
    [MemberData(nameof(Rfc6979Vectors))]
    public void Managed_verifier_accepts_rfc6979_vectors_like_the_platform(string message, string r, string s)
    {
        byte[] publicKey = new byte[] { 0x04 }.Concat(Convert.FromHexString(PublicX)).Concat(Convert.FromHexString(PublicY)).ToArray();
        byte[] digest = SHA256.HashData(Encoding.ASCII.GetBytes(message));
        byte[] signature = Convert.FromHexString(r + s);

        using var platform = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = Convert.FromHexString(PublicX), Y = Convert.FromHexString(PublicY) },
        });
        Assert.True(platform.VerifyHash(digest, signature));
        Assert.True(P256.IsValidPublicKey(publicKey));
        Assert.True(P256.Verify(publicKey, digest, signature));
        Assert.True(ReplaySignature.Verify(publicKey, digest, signature));

        digest[0] ^= 1;
        Assert.False(P256.Verify(publicKey, digest, signature));
    }

    [Fact]
    public void Managed_verifier_agrees_with_platform_signatures()
    {
        var random = new System.Random(8001);
        for (int i = 0; i < 25; i++)
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            byte[] publicKey = ReplaySignature.ExportPublicKey(key);
            var digest = new byte[32];
            random.NextBytes(digest);
            byte[] signature = ReplaySignature.Sign(digest, key);
            Assert.True(P256.Verify(publicKey, digest, signature));

            byte[] tampered = (byte[])signature.Clone();
            tampered[random.Next(64)] ^= (byte)(1 << random.Next(8));
            Assert.Equal(key.VerifyHash(digest, tampered), P256.Verify(publicKey, digest, tampered));
        }
    }

    [Fact]
    public void Malformed_keys_and_signatures_are_rejected()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        byte[] publicKey = ReplaySignature.ExportPublicKey(key);
        byte[] digest = SHA256.HashData(new byte[] { 1, 2, 3 });
        byte[] signature = ReplaySignature.Sign(digest, key);
        byte[] n = Convert.FromHexString("FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632551");

        Assert.False(P256.Verify(publicKey, digest.AsSpan(0, 31), signature));
        Assert.False(P256.Verify(publicKey, digest, signature.AsSpan(0, 63)));
        Assert.False(P256.Verify(publicKey.AsSpan(1), digest, signature));
        byte[] compressedPrefix = (byte[])publicKey.Clone();
        compressedPrefix[0] = 0x02;
        Assert.False(P256.Verify(compressedPrefix, digest, signature));
        byte[] offCurve = (byte[])publicKey.Clone();
        offCurve[64] ^= 1;
        Assert.False(P256.IsValidPublicKey(offCurve));
        Assert.False(P256.Verify(offCurve, digest, signature));
        byte[] coordinateTooLarge = (byte[])publicKey.Clone();
        Array.Fill(coordinateTooLarge, (byte)0xFF, 1, 32);
        Assert.False(P256.IsValidPublicKey(coordinateTooLarge));

        Assert.False(P256.Verify(publicKey, digest, new byte[64]));
        Assert.False(P256.Verify(publicKey, digest, n.Concat(signature.Skip(32)).ToArray()));
        Assert.False(P256.Verify(publicKey, digest, signature.Take(32).Concat(n).ToArray()));
        Assert.False(P256.Verify(publicKey, digest, signature.Take(32).Concat(new byte[32]).ToArray()));

        using var otherCurve = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        Assert.Throws<ArgumentException>(() => ReplaySignature.Sign(digest, otherCurve));
        Assert.Throws<ArgumentException>(() => ReplaySignature.Sign(new byte[31], key));
        Assert.Throws<ArgumentException>(() => ReplaySignature.ExportPublicKey(otherCurve));
    }
}
