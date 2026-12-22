using CKN.Sdk.Game.Lockstep;
using CKN.Sdk.Primitives;

namespace CKN.Sdk.Game.Replay
{
    /// <summary>
    /// Bounds applied when reading a replay. Replays from disk or the network are untrusted input: every size is capped
    /// before memory is allocated, and decompressed output is capped separately so a small file cannot expand without
    /// limit (decompression bomb).
    /// </summary>
    public sealed class ReplayLimits
    {
        /// <summary>Creates limits.</summary>
        /// <exception cref="System.ArgumentOutOfRangeException">A value is out of range.</exception>
        public ReplayLimits(
            long maxFileBytes = 64L * 1024 * 1024,
            long maxDecompressedBytes = 256L * 1024 * 1024,
            int maxKeyframeBytes = 32 * 1024 * 1024,
            int maxGameDataBytes = 256 * 1024,
            int maxResultBytes = 64 * 1024,
            int maxTurns = 1000000,
            LockstepLimits? bundleLimits = null)
        {
            MaxFileBytes = Guard.InRange(maxFileBytes, 16, long.MaxValue, nameof(maxFileBytes));
            MaxDecompressedBytes = Guard.InRange(maxDecompressedBytes, 16, long.MaxValue, nameof(maxDecompressedBytes));
            MaxKeyframeBytes = Guard.InRange(maxKeyframeBytes, 0, 1024 * 1024 * 1024, nameof(maxKeyframeBytes));
            MaxGameDataBytes = Guard.InRange(maxGameDataBytes, 0, 64 * 1024 * 1024, nameof(maxGameDataBytes));
            MaxResultBytes = Guard.InRange(maxResultBytes, 0, 64 * 1024 * 1024, nameof(maxResultBytes));
            MaxTurns = Guard.InRange(maxTurns, 1, int.MaxValue - 1, nameof(maxTurns));
            BundleLimits = bundleLimits ?? LockstepLimits.Default;
        }

        /// <summary>Defaults: 64 MiB files, 256 MiB decompressed, 32 MiB keyframes, 256 KiB game data, 64 KiB results, one million turns (about 28 hours at 10 turns per second).</summary>
        public static ReplayLimits Default { get; } = new ReplayLimits();

        /// <summary>Largest stored (compressed) replay in bytes.</summary>
        public long MaxFileBytes { get; }

        /// <summary>Largest decompressed record stream in bytes.</summary>
        public long MaxDecompressedBytes { get; }

        /// <summary>Largest keyframe snapshot in bytes.</summary>
        public int MaxKeyframeBytes { get; }

        /// <summary>Largest game-defined header data (map, settings, player slots) in bytes.</summary>
        public int MaxGameDataBytes { get; }

        /// <summary>Largest game-defined result data in the footer in bytes.</summary>
        public int MaxResultBytes { get; }

        /// <summary>Largest number of turn bundles.</summary>
        public int MaxTurns { get; }

        /// <summary>Limits applied to each turn bundle (player count is further restricted to the header's).</summary>
        public LockstepLimits BundleLimits { get; }
    }
}
