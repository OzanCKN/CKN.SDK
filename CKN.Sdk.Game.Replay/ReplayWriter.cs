using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using CKN.Sdk.Game.Lockstep;
using CKN.Sdk.Primitives;
using CKN.Sdk.Primitives.Binary;

namespace CKN.Sdk.Game.Replay
{
    /// <summary>
    /// Streams a replay to any writable <see cref="Stream"/> while the match runs. The writer enforces the same ordering
    /// rules the reader checks (consecutive turns, checkpoints and keyframes only for executed turns, one footer), so a
    /// file it produces always reads back.
    /// </summary>
    /// <remarks>
    /// Typical flow: create with the header, append every closed bundle, a checkpoint every K turns and optional keyframes,
    /// call <see cref="Complete"/> with the footer, optionally <see cref="AppendSignature"/> with a signature over the
    /// returned digest, then dispose. The class is not thread-safe.
    /// </remarks>
    public sealed class ReplayWriter : IDisposable
    {
        private readonly Stream _output;
        private readonly Stream _body;
        private readonly bool _leaveOpen;
        private readonly IncrementalHash _digest;
        private readonly ByteBufferWriter _scratch = new ByteBufferWriter(256);
        private readonly LockstepLimits _bundleLimits;
        private int _nextTurn;
        private int _lastCheckpointTurn = -1;
        private int _lastKeyframeTurn = -1;
        private State _state;

        /// <summary>Starts a replay: writes the preamble and the header record.</summary>
        /// <param name="output">Destination stream.</param>
        /// <param name="header">Replay header.</param>
        /// <param name="compress">True (default) to Deflate-compress the records.</param>
        /// <param name="leaveOpen">True to leave <paramref name="output"/> open on dispose.</param>
        /// <param name="bundleLimits">Limits bundles must satisfy; <see cref="LockstepLimits.Default"/> when null.</param>
        public ReplayWriter(Stream output, ReplayHeader header, bool compress = true, bool leaveOpen = false, LockstepLimits? bundleLimits = null)
        {
            _output = Guard.NotNull(output, nameof(output));
            Guard.NotNull(header, nameof(header));
            if (!output.CanWrite)
            {
                throw new ArgumentException("The stream must be writable.", nameof(output));
            }

            _leaveOpen = leaveOpen;
            _bundleLimits = bundleLimits ?? LockstepLimits.Default;
            if (header.PlayerCount > _bundleLimits.MaxPlayers)
            {
                throw new ArgumentException("The header has more players than the bundle limits allow.", nameof(header));
            }

            PlayerCount = header.PlayerCount;
            var preamble = new byte[ReplayFormat.PreambleLength];
            ReplayFormat.Magic.CopyTo(preamble, 0);
            preamble[4] = (byte)(ReplayFormat.ContainerVersion & 0xFF);
            preamble[5] = (byte)(ReplayFormat.ContainerVersion >> 8);
            preamble[6] = compress ? ReplayFormat.CompressionDeflate : ReplayFormat.CompressionNone;
            _output.Write(preamble, 0, preamble.Length);
            _body = compress ? new DeflateStream(_output, CompressionLevel.Optimal, leaveOpen: true) : _output;

            _digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            _digest.AppendData(ReplayFormat.DigestDomain);
            header.WritePayload(_scratch);
            WriteRecord(ReplayFormat.RecordHeader, _scratch.WrittenSpan, hashed: true);
        }

        private enum State
        {
            Body,
            Completed,
            Signed,
            Disposed,
        }

        /// <summary>Number of player slots from the header.</summary>
        public int PlayerCount { get; }

        /// <summary>Turn the next bundle must have.</summary>
        public int NextTurn => _nextTurn;

        /// <summary>Appends a turn bundle; turns must be consecutive from 0.</summary>
        /// <exception cref="InvalidOperationException">The replay is completed or the turn is not the next one.</exception>
        /// <exception cref="ArgumentException">The bundle uses a slot outside the header's player count.</exception>
        public void AppendBundle(TurnBundle bundle)
        {
            Guard.NotNull(bundle, nameof(bundle));
            EnsureState(State.Body);
            if (bundle.Turn != _nextTurn)
            {
                throw new InvalidOperationException("Bundles must be appended for consecutive turns starting at 0.");
            }

            ReadOnlySpan<CommandEnvelope> commands = bundle.AsSpan();
            for (int i = 0; i < commands.Length; i++)
            {
                if (commands[i].PlayerSlot >= PlayerCount)
                {
                    throw new ArgumentException("The bundle contains a slot outside the header's player count.", nameof(bundle));
                }
            }

            _scratch.Clear();
            LockstepCodec.Encode(bundle, _scratch);
            if (_scratch.WrittenCount > _bundleLimits.MaxBundleBytes)
            {
                throw new ArgumentException("The bundle exceeds the configured bundle limit.", nameof(bundle));
            }

            WriteRecord(ReplayFormat.RecordBundle, _scratch.WrittenSpan, hashed: true);
            _nextTurn++;
        }

        /// <summary>Appends a state checksum taken after an already appended turn.</summary>
        public void AppendCheckpoint(StateChecksum checksum)
        {
            EnsureState(State.Body);
            if (checksum.Turn < 0 || checksum.Turn >= _nextTurn || checksum.Turn <= _lastCheckpointTurn)
            {
                throw new InvalidOperationException("Checkpoints must refer to appended turns in increasing order.");
            }

            _scratch.Clear();
            _scratch.WriteVarUInt64((ulong)checksum.Turn);
            _scratch.WriteUInt64(checksum.Hash);
            WriteRecord(ReplayFormat.RecordCheckpoint, _scratch.WrittenSpan, hashed: true);
            _lastCheckpointTurn = checksum.Turn;
        }

        /// <summary>Appends a full snapshot taken after an already appended turn (for seeking).</summary>
        public void AppendKeyframe(int turn, ReadOnlySpan<byte> snapshot)
        {
            EnsureState(State.Body);
            if (turn < 0 || turn >= _nextTurn || turn <= _lastKeyframeTurn)
            {
                throw new InvalidOperationException("Keyframes must refer to appended turns in increasing order.");
            }

            _scratch.Clear();
            _scratch.WriteVarUInt64((ulong)turn);
            _scratch.WriteLengthPrefixedBytes(snapshot);
            WriteRecord(ReplayFormat.RecordKeyframe, _scratch.WrittenSpan, hashed: true);
            _lastKeyframeTurn = turn;
        }

        /// <summary>Writes the footer and returns the replay digest (SHA-256) to sign.</summary>
        /// <exception cref="ArgumentException">The footer's turn count does not match the appended bundles.</exception>
        public byte[] Complete(ReplayFooter footer)
        {
            Guard.NotNull(footer, nameof(footer));
            EnsureState(State.Body);
            if (footer.TurnCount != _nextTurn)
            {
                throw new ArgumentException("The footer's turn count must equal the number of appended bundles.", nameof(footer));
            }

            _scratch.Clear();
            footer.WritePayload(_scratch);
            WriteRecord(ReplayFormat.RecordFooter, _scratch.WrittenSpan, hashed: true);
            _state = State.Completed;
            return _digest.GetHashAndReset();
        }

        /// <summary>Appends the signature over the digest returned by <see cref="Complete"/>.</summary>
        public void AppendSignature(ReadOnlySpan<byte> signature)
        {
            EnsureState(State.Completed);
            if (signature.Length != Cryptography.P256.SignatureLength)
            {
                throw new ArgumentException("A P-256 signature is 64 bytes (r ‖ s).", nameof(signature));
            }

            WriteRecord(ReplayFormat.RecordSignature, signature, hashed: false);
            _state = State.Signed;
        }

        /// <summary>Flushes the compressed stream and releases resources.</summary>
        public void Dispose()
        {
            if (_state == State.Disposed)
            {
                return;
            }

            _state = State.Disposed;
            if (!ReferenceEquals(_body, _output))
            {
                _body.Dispose();
            }

            _output.Flush();
            if (!_leaveOpen)
            {
                _output.Dispose();
            }

            _digest.Dispose();
        }

        private void WriteRecord(byte type, ReadOnlySpan<byte> payload, bool hashed)
        {
            Span<byte> prefix = stackalloc byte[1 + VarInt.MaxLength64];
            prefix[0] = type;
            VarInt.TryWrite(prefix.Slice(1), (ulong)payload.Length, out int lengthBytes);
            byte[] prefixArray = prefix.Slice(0, 1 + lengthBytes).ToArray();
            byte[] payloadArray = payload.ToArray();
            _body.Write(prefixArray, 0, prefixArray.Length);
            _body.Write(payloadArray, 0, payloadArray.Length);
            if (hashed)
            {
                _digest.AppendData(prefixArray);
                _digest.AppendData(payloadArray);
            }
        }

        private void EnsureState(State expected)
        {
            if (_state != expected)
            {
                throw new InvalidOperationException(_state == State.Disposed ? "The writer is disposed." : "The operation is not valid in the writer's current state (" + _state.ToString() + ").");
            }
        }
    }
}
