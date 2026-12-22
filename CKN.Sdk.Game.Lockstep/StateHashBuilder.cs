using System;
using CKN.Sdk.Game.Math;
using CKN.Sdk.Primitives.Hashing;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>
    /// Incremental 64-bit state hash (xxHash64 over a canonical little-endian byte stream). Systems append their state in a
    /// fixed, documented order; the same state always yields the same hash on every runtime, which is what checksums,
    /// replays and the desync tool compare.
    /// </summary>
    /// <remarks>
    /// Only explicit-width methods exist on purpose: an overload set like <c>Add(int)</c>/<c>Add(long)</c> would let a type
    /// change silently alter the byte stream and break every stored hash. Use <see cref="AddTag"/> to separate sections so
    /// that two different layouts cannot produce the same stream by accident.
    /// </remarks>
    public sealed class StateHashBuilder
    {
        private readonly XxHash64 _hash;
        private readonly ulong _seed;

        /// <summary>Creates a builder.</summary>
        /// <param name="seed">Hash seed; all peers must use the same value (default 0).</param>
        public StateHashBuilder(ulong seed = 0)
        {
            _seed = seed;
            _hash = new XxHash64(seed);
        }

        /// <summary>Number of bytes appended since the last reset.</summary>
        public ulong Length => _hash.Length;

        /// <summary>Starts a new hash with the same seed.</summary>
        public void Reset() => _hash.Reset(_seed);

        /// <summary>Appends a section tag (for example a four-character code) to separate state sections.</summary>
        public StateHashBuilder AddTag(uint tag)
        {
            _hash.AppendUInt32(tag);
            return this;
        }

        /// <summary>Appends one byte.</summary>
        public StateHashBuilder AddByte(byte value)
        {
            _hash.AppendByte(value);
            return this;
        }

        /// <summary>Appends a boolean as one byte (0 or 1).</summary>
        public StateHashBuilder AddBoolean(bool value)
        {
            _hash.AppendBoolean(value);
            return this;
        }

        /// <summary>Appends a 32-bit signed integer.</summary>
        public StateHashBuilder AddInt32(int value)
        {
            _hash.AppendInt32(value);
            return this;
        }

        /// <summary>Appends a 32-bit unsigned integer.</summary>
        public StateHashBuilder AddUInt32(uint value)
        {
            _hash.AppendUInt32(value);
            return this;
        }

        /// <summary>Appends a 64-bit signed integer.</summary>
        public StateHashBuilder AddInt64(long value)
        {
            _hash.AppendInt64(value);
            return this;
        }

        /// <summary>Appends a 64-bit unsigned integer.</summary>
        public StateHashBuilder AddUInt64(ulong value)
        {
            _hash.AppendUInt64(value);
            return this;
        }

        /// <summary>Appends a fixed-point number (its raw 64-bit value).</summary>
        public StateHashBuilder AddFixed(Fixed64 value)
        {
            _hash.AppendInt64(value.RawValue);
            return this;
        }

        /// <summary>Appends a 2D vector (X then Y).</summary>
        public StateHashBuilder AddVector(FixedVector2 value)
        {
            _hash.AppendInt64(value.X.RawValue);
            _hash.AppendInt64(value.Y.RawValue);
            return this;
        }

        /// <summary>Appends a 3D vector (X, Y, Z).</summary>
        public StateHashBuilder AddVector(FixedVector3 value)
        {
            _hash.AppendInt64(value.X.RawValue);
            _hash.AppendInt64(value.Y.RawValue);
            _hash.AppendInt64(value.Z.RawValue);
            return this;
        }

        /// <summary>Appends an angle (its 16-bit binary angle as a 32-bit integer).</summary>
        public StateHashBuilder AddAngle(FixedAngle value)
        {
            _hash.AppendInt32(value.Units);
            return this;
        }

        /// <summary>Appends raw bytes (no length prefix; use <see cref="AddLengthPrefixed"/> for variable-length data).</summary>
        public StateHashBuilder AddBytes(ReadOnlySpan<byte> value)
        {
            _hash.Append(value);
            return this;
        }

        /// <summary>Appends a 32-bit length followed by the bytes, so adjacent variable-length fields cannot run together.</summary>
        public StateHashBuilder AddLengthPrefixed(ReadOnlySpan<byte> value)
        {
            _hash.AppendInt32(value.Length);
            _hash.Append(value);
            return this;
        }

        /// <summary>Hash of everything appended so far (the builder can keep appending).</summary>
        public ulong ToHash() => _hash.GetCurrentHash();

        /// <summary>Hash of everything appended so far, labelled with a turn.</summary>
        public StateChecksum ToChecksum(int turn) => new StateChecksum(turn, _hash.GetCurrentHash());
    }
}
