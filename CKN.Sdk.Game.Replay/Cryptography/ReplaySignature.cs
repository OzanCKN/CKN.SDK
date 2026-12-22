using System;
using System.Security.Cryptography;
using CKN.Sdk.Primitives;

namespace CKN.Sdk.Game.Replay.Cryptography
{
    /// <summary>
    /// Signs replay digests on the server (validator) and verifies them anywhere. Signatures are ECDSA P-256 over the
    /// SHA-256 replay digest, encoded as IEEE P1363 (r ‖ s, 64 bytes).
    /// </summary>
    public static class ReplaySignature
    {
        /// <summary>
        /// Signs a digest with a P-256 private key using the platform implementation, then verifies the result with the
        /// portable verifier so a key on the wrong curve or a faulty provider fails closed instead of producing replays no
        /// client can verify.
        /// </summary>
        /// <param name="digest">Replay digest from <see cref="ReplayWriter.Complete"/> (32 bytes).</param>
        /// <param name="privateKey">P-256 private key. Keep it in a secret store, never in the repository.</param>
        /// <returns>The 64-byte signature.</returns>
        /// <exception cref="ArgumentException">The digest length or the key curve is wrong.</exception>
        /// <exception cref="CryptographicException">The provider produced an invalid signature.</exception>
        public static byte[] Sign(ReadOnlySpan<byte> digest, ECDsa privateKey)
        {
            Guard.NotNull(privateKey, nameof(privateKey));
            if (digest.Length != P256.DigestLength)
            {
                throw new ArgumentException("A SHA-256 digest is 32 bytes.", nameof(digest));
            }

            byte[] publicKey = ExportPublicKey(privateKey);
            byte[] signature = privateKey.SignHash(digest.ToArray());
            if (signature.Length != P256.SignatureLength || !P256.Verify(publicKey, digest, signature))
            {
                throw new CryptographicException("The platform produced a signature that does not verify on P-256.");
            }

            return signature;
        }

        /// <summary>Verifies a replay signature with the portable verifier.</summary>
        public static bool Verify(ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> digest, ReadOnlySpan<byte> signature) =>
            P256.Verify(publicKey, digest, signature);

        /// <summary>Exports the uncompressed SEC1 public key (0x04 ‖ X ‖ Y) of a P-256 key.</summary>
        /// <exception cref="ArgumentException">The key is not a P-256 key.</exception>
        public static byte[] ExportPublicKey(ECDsa key)
        {
            Guard.NotNull(key, nameof(key));
            ECParameters parameters = key.ExportParameters(includePrivateParameters: false);
            byte[]? x = parameters.Q.X;
            byte[]? y = parameters.Q.Y;
            if (x == null || y == null || x.Length != 32 || y.Length != 32)
            {
                throw new ArgumentException("The key is not a P-256 key.", nameof(key));
            }

            var publicKey = new byte[P256.PublicKeyLength];
            publicKey[0] = 0x04;
            x.CopyTo(publicKey, 1);
            y.CopyTo(publicKey, 33);
            if (!P256.IsValidPublicKey(publicKey))
            {
                throw new ArgumentException("The key's public point is not on P-256.", nameof(key));
            }

            return publicKey;
        }
    }
}
