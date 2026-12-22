using CKN.Sdk.Primitives;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>
    /// Hard limits applied to every command batch and turn bundle. They bound memory, CPU and bandwidth per turn no matter
    /// what a client or a tampered relay sends. The relay checks syntax, size, rate and turn window; the simulation checks
    /// semantics (ownership, cost, placement). Defaults follow the CKN Strategy budget PERF-09: bundles ≤ 1,200 bytes
    /// (fits common MTUs without fragmentation) and about 4 kbit/s average upstream per player.
    /// </summary>
    public sealed class LockstepLimits
    {
        /// <summary>Creates limits. All values are validated; nothing is silently clamped.</summary>
        /// <param name="maxPlayers">Number of player slots (1–255).</param>
        /// <param name="maxPayloadBytes">Largest command payload (0–65,535 bytes).</param>
        /// <param name="maxCommandsPerPlayerPerTurn">Largest number of commands one player may have in one turn (1–1,024).</param>
        /// <param name="maxBatchBytes">Largest client → relay batch (16–65,535 bytes).</param>
        /// <param name="maxBundleBytes">Largest relay → client bundle (16–1 MiB). The relay defers commands to later turns to stay under it.</param>
        /// <param name="maxTurnWindow">How many turns ahead of the open turn a batch may target (1–1,024); also the client buffer size.</param>
        /// <param name="rateLimitBytesPerTurn">Sustained upstream allowance per player and turn (1–65,535 bytes).</param>
        /// <param name="rateLimitBurstBytes">Upstream burst allowance per player (at least one maximal batch).</param>
        /// <exception cref="System.ArgumentOutOfRangeException">A value is out of its documented range.</exception>
        public LockstepLimits(
            int maxPlayers = 16,
            int maxPayloadBytes = 256,
            int maxCommandsPerPlayerPerTurn = 32,
            int maxBatchBytes = 1200,
            int maxBundleBytes = 1200,
            int maxTurnWindow = 16,
            int rateLimitBytesPerTurn = 100,
            int rateLimitBurstBytes = 2400)
        {
            MaxPlayers = Guard.InRange(maxPlayers, 1, 255, nameof(maxPlayers));
            MaxPayloadBytes = Guard.InRange(maxPayloadBytes, 0, 65535, nameof(maxPayloadBytes));
            MaxCommandsPerPlayerPerTurn = Guard.InRange(maxCommandsPerPlayerPerTurn, 1, 1024, nameof(maxCommandsPerPlayerPerTurn));
            MaxBatchBytes = Guard.InRange(maxBatchBytes, 16, 65535, nameof(maxBatchBytes));
            MaxBundleBytes = Guard.InRange(maxBundleBytes, 16, 1024 * 1024, nameof(maxBundleBytes));
            MaxTurnWindow = Guard.InRange(maxTurnWindow, 1, 1024, nameof(maxTurnWindow));
            RateLimitBytesPerTurn = Guard.InRange(rateLimitBytesPerTurn, 1, 65535, nameof(rateLimitBytesPerTurn));
            RateLimitBurstBytes = Guard.InRange(rateLimitBurstBytes, maxBatchBytes, 1024 * 1024, nameof(rateLimitBurstBytes));
        }

        /// <summary>
        /// Default limits: 16 players, 256-byte payloads, 32 commands per player and turn, 1,200-byte batches and bundles,
        /// a 16-turn window and an upstream cap of 100 bytes per turn (8 kbit/s at 10 turns per second, twice the PERF-09
        /// average so normal play never hits it) with a 2,400-byte burst.
        /// </summary>
        public static LockstepLimits Default { get; } = new LockstepLimits();

        /// <summary>Number of player slots (slots are 0 … MaxPlayers − 1).</summary>
        public int MaxPlayers { get; }

        /// <summary>Largest command payload in bytes.</summary>
        public int MaxPayloadBytes { get; }

        /// <summary>Largest number of commands one player may place in one turn.</summary>
        public int MaxCommandsPerPlayerPerTurn { get; }

        /// <summary>Largest encoded client → relay batch in bytes.</summary>
        public int MaxBatchBytes { get; }

        /// <summary>Largest encoded relay → client bundle in bytes (also the decoder's input limit).</summary>
        public int MaxBundleBytes { get; }

        /// <summary>How many turns ahead of the open turn a batch may target, and how far ahead a client buffers bundles.</summary>
        public int MaxTurnWindow { get; }

        /// <summary>Upstream bytes a player earns per closed turn (token bucket refill).</summary>
        public int RateLimitBytesPerTurn { get; }

        /// <summary>Token bucket capacity in bytes.</summary>
        public int RateLimitBurstBytes { get; }
    }
}
