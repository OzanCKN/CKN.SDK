using System;
using CKN.Sdk.Primitives;
using CKN.Sdk.Primitives.Binary;

namespace CKN.Sdk.Game.Replay
{
    /// <summary>
    /// Everything needed to re-simulate a match: which game and build recorded it, the simulation and rules hashes that
    /// must match the player's installation, the match seed, the turn length, the player count and opaque game data
    /// (map identity, settings, validated player loadouts) that the game serialises itself.
    /// </summary>
    public sealed class ReplayHeader
    {
        private readonly byte[] _simulationHash;
        private readonly byte[] _rulesHash;
        private readonly byte[] _gameData;

        /// <summary>Creates a header and validates every field.</summary>
        /// <param name="gameId">Stable game identifier, printable ASCII, 1–64 characters.</param>
        /// <param name="gameBuild">Build identifier, printable ASCII, 1–64 characters.</param>
        /// <param name="simulationHash">SHA-256 of the simulation binary (32 bytes).</param>
        /// <param name="rulesHash">SHA-256 of the compiled rules data (32 bytes).</param>
        /// <param name="seed">Match seed.</param>
        /// <param name="turnMilliseconds">Turn length (1–10,000 ms).</param>
        /// <param name="playerCount">Number of player slots (1–255).</param>
        /// <param name="createdUnixMilliseconds">Recording time, informational only (never used by the simulation).</param>
        /// <param name="gameData">Game-defined data (map, settings, players).</param>
        /// <exception cref="ArgumentException">A field is invalid.</exception>
        public ReplayHeader(
            string gameId,
            string gameBuild,
            ReadOnlySpan<byte> simulationHash,
            ReadOnlySpan<byte> rulesHash,
            ulong seed,
            int turnMilliseconds,
            int playerCount,
            long createdUnixMilliseconds,
            ReadOnlySpan<byte> gameData)
        {
            GameId = ValidateIdentifier(gameId, nameof(gameId));
            GameBuild = ValidateIdentifier(gameBuild, nameof(gameBuild));
            if (simulationHash.Length != ReplayFormat.ContentHashLength)
            {
                throw new ArgumentException("The simulation hash is 32 bytes.", nameof(simulationHash));
            }

            if (rulesHash.Length != ReplayFormat.ContentHashLength)
            {
                throw new ArgumentException("The rules hash is 32 bytes.", nameof(rulesHash));
            }

            _simulationHash = simulationHash.ToArray();
            _rulesHash = rulesHash.ToArray();
            Seed = seed;
            TurnMilliseconds = Guard.InRange(turnMilliseconds, 1, 10000, nameof(turnMilliseconds));
            PlayerCount = Guard.InRange(playerCount, 1, 255, nameof(playerCount));
            CreatedUnixMilliseconds = createdUnixMilliseconds;
            _gameData = gameData.ToArray();
        }

        /// <summary>Stable game identifier.</summary>
        public string GameId { get; }

        /// <summary>Build identifier.</summary>
        public string GameBuild { get; }

        /// <summary>SHA-256 of the simulation binary.</summary>
        public ReadOnlySpan<byte> SimulationHash => _simulationHash;

        /// <summary>SHA-256 of the compiled rules data.</summary>
        public ReadOnlySpan<byte> RulesHash => _rulesHash;

        /// <summary>Match seed.</summary>
        public ulong Seed { get; }

        /// <summary>Turn length in milliseconds.</summary>
        public int TurnMilliseconds { get; }

        /// <summary>Number of player slots.</summary>
        public int PlayerCount { get; }

        /// <summary>Recording time in Unix milliseconds (informational only).</summary>
        public long CreatedUnixMilliseconds { get; }

        /// <summary>Game-defined data.</summary>
        public ReadOnlySpan<byte> GameData => _gameData;

        internal void WritePayload(ByteBufferWriter writer)
        {
            writer.WriteVarUInt64(ReplayFormat.HeaderVersion);
            WriteIdentifier(writer, GameId);
            WriteIdentifier(writer, GameBuild);
            writer.WriteBytes(_simulationHash);
            writer.WriteBytes(_rulesHash);
            writer.WriteUInt64(Seed);
            writer.WriteUInt16((ushort)TurnMilliseconds);
            writer.WriteByte((byte)PlayerCount);
            writer.WriteInt64(CreatedUnixMilliseconds);
            writer.WriteLengthPrefixedBytes(_gameData);
        }

        internal static ReplayError TryRead(ReadOnlySpan<byte> payload, ReplayLimits limits, out ReplayHeader? header)
        {
            header = null;
            var reader = new SpanReader(payload);
            if (!reader.TryReadVarUInt64(out ulong version))
            {
                return ReplayError.Malformed;
            }

            if (version != ReplayFormat.HeaderVersion)
            {
                return ReplayError.UnsupportedVersion;
            }

            if (!TryReadIdentifier(ref reader, out string? gameId) || !TryReadIdentifier(ref reader, out string? gameBuild))
            {
                return ReplayError.Malformed;
            }

            if (!reader.TryReadBytes(ReplayFormat.ContentHashLength, out ReadOnlySpan<byte> simulationHash) ||
                !reader.TryReadBytes(ReplayFormat.ContentHashLength, out ReadOnlySpan<byte> rulesHash) ||
                !reader.TryReadUInt64(out ulong seed) ||
                !reader.TryReadUInt16(out ushort turnMilliseconds) ||
                !reader.TryReadByte(out byte playerCount) ||
                !reader.TryReadInt64(out long created))
            {
                return ReplayError.Truncated;
            }

            if (turnMilliseconds == 0 || turnMilliseconds > 10000 || playerCount == 0 || playerCount > limits.BundleLimits.MaxPlayers)
            {
                return ReplayError.Malformed;
            }

            if (!reader.TryReadLengthPrefixedBytes(limits.MaxGameDataBytes, out ReadOnlySpan<byte> gameData))
            {
                return ReplayError.Malformed;
            }

            if (!reader.IsAtEnd)
            {
                return ReplayError.TrailingBytes;
            }

            header = new ReplayHeader(gameId!, gameBuild!, simulationHash, rulesHash, seed, turnMilliseconds, playerCount, created, gameData);
            return ReplayError.None;
        }

        private static string ValidateIdentifier(string value, string paramName)
        {
            Guard.NotNullOrEmpty(value, paramName);
            if (value.Length > ReplayFormat.MaxIdentifierLength)
            {
                throw new ArgumentException("Identifiers are at most 64 characters.", paramName);
            }

            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] < 0x20 || value[i] > 0x7E)
                {
                    throw new ArgumentException("Identifiers are printable ASCII.", paramName);
                }
            }

            return value;
        }

        private static void WriteIdentifier(ByteBufferWriter writer, string value)
        {
            writer.WriteVarUInt64((ulong)value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                writer.WriteByte((byte)value[i]);
            }
        }

        private static bool TryReadIdentifier(ref SpanReader reader, out string? value)
        {
            value = null;
            if (!reader.TryReadLengthPrefixedBytes(ReplayFormat.MaxIdentifierLength, out ReadOnlySpan<byte> bytes) || bytes.Length == 0)
            {
                return false;
            }

            var chars = new char[bytes.Length];
            for (int i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] < 0x20 || bytes[i] > 0x7E)
                {
                    return false;
                }

                chars[i] = (char)bytes[i];
            }

            value = new string(chars);
            return true;
        }
    }
}
