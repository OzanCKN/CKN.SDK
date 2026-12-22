using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using CKN.Sdk.Game.Lockstep;
using CKN.Sdk.Game.Replay.Cryptography;
using CKN.Sdk.Primitives;
using CKN.Sdk.Primitives.Binary;

namespace CKN.Sdk.Game.Replay
{
    /// <summary>
    /// Strict streaming replay reader for untrusted files. It validates the container, the record order, every bundle
    /// (canonical lockstep encoding, slots within the header's player count, consecutive turns) and all sizes before
    /// allocating, and computes the digest the signature covers. Format errors are returned as <see cref="ReplayError"/>
    /// values, never thrown; only I/O failures of the underlying stream surface as exceptions.
    /// </summary>
    public sealed class ReplayReader : IDisposable
    {
        private const int HeaderOverhead = 512;
        private const int CheckpointMaxLength = VarInt.MaxLength32 + 8;
        private const int FooterOverhead = VarInt.MaxLength32 + 1 + VarInt.MaxLength32;

        private readonly Stream _input;
        private readonly bool _leaveOpen;
        private readonly BoundedReadStream _file;
        private readonly Stream? _decompressor;
        private readonly BoundedReadStream _body;
        private readonly ReplayLimits _limits;
        private readonly IncrementalHash _digestHash;
        private readonly byte[] _frame = new byte[1 + VarInt.MaxLength64];
        private LockstepLimits _bundleLimits;
        private Phase _phase;
        private ReplayError _failure;
        private int _nextTurn;
        private int _lastCheckpointTurn = -1;
        private int _lastKeyframeTurn = -1;
        private byte[]? _digest;
        private byte[]? _signature;

        private ReplayReader(Stream input, bool leaveOpen, ReplayLimits limits, BoundedReadStream file, Stream? decompressor, BoundedReadStream body)
        {
            _input = input;
            _leaveOpen = leaveOpen;
            _limits = limits;
            _file = file;
            _decompressor = decompressor;
            _body = body;
            _bundleLimits = limits.BundleLimits;
            _digestHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            _digestHash.AppendData(ReplayFormat.DigestDomain);
            Header = null!;
        }

        private enum Phase
        {
            Body,
            AfterFooter,
            AfterSignature,
            Ended,
            Failed,
        }

        /// <summary>The replay header.</summary>
        public ReplayHeader Header { get; private set; }

        /// <summary>The footer once it has been read.</summary>
        public ReplayFooter? Footer { get; private set; }

        /// <summary>Detail of the last <see cref="ReplayError.InvalidBundle"/>.</summary>
        public LockstepError LastBundleError { get; private set; }

        /// <summary>Number of bundles read so far.</summary>
        public int TurnCount => _nextTurn;

        /// <summary>SHA-256 digest of the replay (available once the footer was read).</summary>
        public ReadOnlySpan<byte> Digest => _digest;

        /// <summary>True when a signature record was read.</summary>
        public bool HasSignature => _signature != null;

        /// <summary>
        /// Opens a replay: checks the preamble and reads the header. The reader owns <paramref name="input"/> unless
        /// <paramref name="leaveOpen"/> is true.
        /// </summary>
        public static ReplayError TryOpen(Stream input, out ReplayReader? reader, ReplayLimits? limits = null, bool leaveOpen = false)
        {
            Guard.NotNull(input, nameof(input));
            reader = null;
            limits ??= ReplayLimits.Default;
            var file = new BoundedReadStream(input, limits.MaxFileBytes);
            var preamble = new byte[ReplayFormat.PreambleLength];
            if (ReadExactly(file, preamble, preamble.Length) != preamble.Length)
            {
                return ReplayError.Truncated;
            }

            for (int i = 0; i < ReplayFormat.Magic.Length; i++)
            {
                if (preamble[i] != ReplayFormat.Magic[i])
                {
                    return ReplayError.BadMagic;
                }
            }

            int version = preamble[4] | (preamble[5] << 8);
            if (version != ReplayFormat.ContainerVersion)
            {
                return ReplayError.UnsupportedVersion;
            }

            Stream? decompressor = null;
            Stream source = file;
            if (preamble[6] == ReplayFormat.CompressionDeflate)
            {
                decompressor = new DeflateStream(file, CompressionMode.Decompress, leaveOpen: true);
                source = decompressor;
            }
            else if (preamble[6] != ReplayFormat.CompressionNone)
            {
                return ReplayError.UnsupportedCompression;
            }

            var candidate = new ReplayReader(input, leaveOpen, limits, file, decompressor, new BoundedReadStream(source, limits.MaxDecompressedBytes));
            ReplayError error = candidate.ReadHeader();
            if (error != ReplayError.None)
            {
                candidate.Dispose();
                return error;
            }

            reader = candidate;
            return ReplayError.None;
        }

        /// <summary>
        /// Reads the next record. Returns <see cref="ReplayError.None"/> with a record of kind
        /// <see cref="ReplayRecordKind.End"/> once the replay was read completely. After an error every further call returns
        /// the same error.
        /// </summary>
        public ReplayError TryReadNext(out ReplayRecord? record)
        {
            record = null;
            if (_phase == Phase.Failed)
            {
                return _failure;
            }

            if (_phase == Phase.Ended)
            {
                record = ReplayRecord.End;
                return ReplayError.None;
            }

            ReplayError error;
            try
            {
                error = ReadNextCore(out record);
            }
            catch (InvalidDataException)
            {
                error = LimitError(ReplayError.CorruptCompression);
            }

            if (error != ReplayError.None)
            {
                record = null;
                _phase = Phase.Failed;
                _failure = error;
            }

            return error;
        }

        /// <summary>Verifies the signature against a P-256 public key; false when unsigned, incomplete or invalid.</summary>
        public bool VerifySignature(ReadOnlySpan<byte> publicKey) =>
            _digest != null && _signature != null && P256.Verify(publicKey, _digest, _signature);

        /// <summary>Releases the decompressor and, unless opened with leaveOpen, the input stream.</summary>
        public void Dispose()
        {
            _decompressor?.Dispose();
            _digestHash.Dispose();
            if (!_leaveOpen)
            {
                _input.Dispose();
            }
        }

        private ReplayError ReadHeader()
        {
            ReplayError error;
            byte type;
            byte[]? payload;
            bool endOfStream;
            try
            {
                error = ReadFrame(out type, out payload, out endOfStream);
            }
            catch (InvalidDataException)
            {
                return LimitError(ReplayError.CorruptCompression);
            }

            if (error != ReplayError.None)
            {
                return error;
            }

            if (endOfStream)
            {
                return ReplayError.Truncated;
            }

            if (type != ReplayFormat.RecordHeader)
            {
                return ReplayError.UnexpectedRecord;
            }

            error = ReplayHeader.TryRead(payload, _limits, out ReplayHeader? header);
            if (error != ReplayError.None)
            {
                return error;
            }

            Header = header!;
            LockstepLimits configured = _limits.BundleLimits;
            _bundleLimits = new LockstepLimits(
                header!.PlayerCount,
                configured.MaxPayloadBytes,
                configured.MaxCommandsPerPlayerPerTurn,
                configured.MaxBatchBytes,
                configured.MaxBundleBytes,
                configured.MaxTurnWindow,
                configured.RateLimitBytesPerTurn,
                configured.RateLimitBurstBytes);
            return ReplayError.None;
        }

        private ReplayError ReadNextCore(out ReplayRecord? record)
        {
            record = null;
            ReplayError error = ReadFrame(out byte type, out byte[]? payload, out bool endOfStream);
            if (error != ReplayError.None)
            {
                return error;
            }

            if (endOfStream)
            {
                if (_phase == Phase.Body)
                {
                    return ReplayError.Truncated;
                }

                _phase = Phase.Ended;
                record = ReplayRecord.End;
                return ReplayError.None;
            }

            switch (type)
            {
                case ReplayFormat.RecordBundle when _phase == Phase.Body:
                    return ReadBundle(payload!, out record);
                case ReplayFormat.RecordCheckpoint when _phase == Phase.Body:
                    return ReadCheckpoint(payload!, out record);
                case ReplayFormat.RecordKeyframe when _phase == Phase.Body:
                    return ReadKeyframe(payload!, out record);
                case ReplayFormat.RecordFooter when _phase == Phase.Body:
                    return ReadFooter(payload!, out record);
                case ReplayFormat.RecordSignature when _phase == Phase.AfterFooter:
                    if (payload!.Length != P256.SignatureLength)
                    {
                        return ReplayError.Malformed;
                    }

                    _signature = payload;
                    _phase = Phase.AfterSignature;
                    record = ReplayRecord.ForSignature(payload);
                    return ReplayError.None;
                default:
                    return ReplayError.UnexpectedRecord;
            }
        }

        private ReplayError ReadBundle(byte[] payload, out ReplayRecord? record)
        {
            record = null;
            LockstepError bundleError = LockstepCodec.TryDecode(payload, _bundleLimits, out TurnBundle? bundle);
            if (bundleError != LockstepError.None)
            {
                LastBundleError = bundleError;
                return ReplayError.InvalidBundle;
            }

            if (bundle!.Turn != _nextTurn)
            {
                return ReplayError.TurnNotSequential;
            }

            if (_nextTurn >= _limits.MaxTurns)
            {
                return ReplayError.TooManyTurns;
            }

            _nextTurn++;
            record = ReplayRecord.ForBundle(bundle);
            return ReplayError.None;
        }

        private ReplayError ReadCheckpoint(byte[] payload, out ReplayRecord? record)
        {
            record = null;
            var reader = new SpanReader(payload);
            if (!reader.TryReadVarUInt32(int.MaxValue, out uint turn) || !reader.TryReadUInt64(out ulong hash))
            {
                return ReplayError.Malformed;
            }

            if (!reader.IsAtEnd)
            {
                return ReplayError.TrailingBytes;
            }

            if ((int)turn >= _nextTurn || (int)turn <= _lastCheckpointTurn)
            {
                return ReplayError.OutOfOrder;
            }

            _lastCheckpointTurn = (int)turn;
            record = ReplayRecord.ForCheckpoint(new StateChecksum((int)turn, hash));
            return ReplayError.None;
        }

        private ReplayError ReadKeyframe(byte[] payload, out ReplayRecord? record)
        {
            record = null;
            var reader = new SpanReader(payload);
            if (!reader.TryReadVarUInt32(int.MaxValue, out uint turn) ||
                !reader.TryReadLengthPrefixedBytes(_limits.MaxKeyframeBytes, out ReadOnlySpan<byte> snapshot))
            {
                return ReplayError.Malformed;
            }

            if (!reader.IsAtEnd)
            {
                return ReplayError.TrailingBytes;
            }

            if ((int)turn >= _nextTurn || (int)turn <= _lastKeyframeTurn)
            {
                return ReplayError.OutOfOrder;
            }

            _lastKeyframeTurn = (int)turn;
            int offset = reader.Position - snapshot.Length;
            record = ReplayRecord.ForKeyframe((int)turn, new ReadOnlyMemory<byte>(payload, offset, snapshot.Length));
            return ReplayError.None;
        }

        private ReplayError ReadFooter(byte[] payload, out ReplayRecord? record)
        {
            record = null;
            ReplayError error = ReplayFooter.TryRead(payload, _limits, out ReplayFooter? footer);
            if (error != ReplayError.None)
            {
                return error;
            }

            if (footer!.TurnCount != _nextTurn)
            {
                return ReplayError.FooterMismatch;
            }

            Footer = footer;
            _digest = _digestHash.GetHashAndReset();
            _phase = Phase.AfterFooter;
            record = ReplayRecord.ForFooter(footer);
            return ReplayError.None;
        }

        private ReplayError ReadFrame(out byte type, out byte[]? payload, out bool endOfStream)
        {
            type = 0;
            payload = null;
            endOfStream = false;
            int first = _body.ReadByte();
            if (first < 0)
            {
                if (_file.LimitExceeded || _body.LimitExceeded)
                {
                    return ReplayError.TooLarge;
                }

                endOfStream = true;
                return ReplayError.None;
            }

            type = (byte)first;
            long maxLength = MaxPayloadLength(type);
            if (maxLength < 0)
            {
                return ReplayError.UnknownRecord;
            }

            _frame[0] = type;
            int lengthBytes = 0;
            while (true)
            {
                int next = _body.ReadByte();
                if (next < 0)
                {
                    return LimitError(ReplayError.Truncated);
                }

                _frame[1 + lengthBytes] = (byte)next;
                lengthBytes++;
                if ((next & 0x80) == 0)
                {
                    break;
                }

                if (lengthBytes == VarInt.MaxLength64)
                {
                    return ReplayError.Malformed;
                }
            }

            if (!VarInt.TryRead(new ReadOnlySpan<byte>(_frame, 1, lengthBytes), out ulong length, out int consumed) || consumed != lengthBytes)
            {
                return ReplayError.Malformed;
            }

            if (length > (ulong)maxLength)
            {
                return ReplayError.TooLarge;
            }

            payload = length == 0 ? Array.Empty<byte>() : new byte[(int)length];
            if (ReadExactly(_body, payload, payload.Length) != payload.Length)
            {
                return LimitError(ReplayError.Truncated);
            }

            if (type != ReplayFormat.RecordSignature)
            {
                _digestHash.AppendData(_frame, 0, 1 + lengthBytes);
                _digestHash.AppendData(payload);
            }

            return ReplayError.None;
        }

        private long MaxPayloadLength(byte type)
        {
            switch (type)
            {
                case ReplayFormat.RecordHeader:
                    return (long)_limits.MaxGameDataBytes + HeaderOverhead;
                case ReplayFormat.RecordBundle:
                    return _limits.BundleLimits.MaxBundleBytes;
                case ReplayFormat.RecordCheckpoint:
                    return CheckpointMaxLength;
                case ReplayFormat.RecordKeyframe:
                    return (long)_limits.MaxKeyframeBytes + (2 * VarInt.MaxLength32);
                case ReplayFormat.RecordFooter:
                    return (long)_limits.MaxResultBytes + FooterOverhead;
                case ReplayFormat.RecordSignature:
                    return P256.SignatureLength;
                default:
                    return -1;
            }
        }

        private ReplayError LimitError(ReplayError otherwise) =>
            _file.LimitExceeded || _body.LimitExceeded ? ReplayError.TooLarge : otherwise;

        private static int ReadExactly(Stream stream, byte[] buffer, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, total, count - total);
                if (read <= 0)
                {
                    break;
                }

                total += read;
            }

            return total;
        }
    }
}
