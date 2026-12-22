using System;
using CKN.Sdk.Game.Lockstep;

namespace CKN.Sdk.Game.Replay
{
    /// <summary>Kind of a record returned by <see cref="ReplayReader.TryReadNext"/>.</summary>
    public enum ReplayRecordKind
    {
        /// <summary>No more records; the replay was read completely.</summary>
        End = 0,

        /// <summary>A turn bundle.</summary>
        Bundle = 1,

        /// <summary>A state checksum.</summary>
        Checkpoint = 2,

        /// <summary>A keyframe snapshot.</summary>
        Keyframe = 3,

        /// <summary>The footer.</summary>
        Footer = 4,

        /// <summary>The signature.</summary>
        Signature = 5,
    }

    /// <summary>One record read from a replay.</summary>
    public sealed class ReplayRecord
    {
        private ReplayRecord(ReplayRecordKind kind, int turn, TurnBundle? bundle, StateChecksum checksum, ReadOnlyMemory<byte> data, ReplayFooter? footer)
        {
            Kind = kind;
            Turn = turn;
            Bundle = bundle;
            Checksum = checksum;
            Data = data;
            Footer = footer;
        }

        /// <summary>Record kind.</summary>
        public ReplayRecordKind Kind { get; }

        /// <summary>Turn of a bundle, checkpoint or keyframe (−1 otherwise).</summary>
        public int Turn { get; }

        /// <summary>The bundle (Bundle records).</summary>
        public TurnBundle? Bundle { get; }

        /// <summary>The checksum (Checkpoint records).</summary>
        public StateChecksum Checksum { get; }

        /// <summary>Snapshot bytes (Keyframe) or signature bytes (Signature).</summary>
        public ReadOnlyMemory<byte> Data { get; }

        /// <summary>The footer (Footer records).</summary>
        public ReplayFooter? Footer { get; }

        internal static ReplayRecord End { get; } = new ReplayRecord(ReplayRecordKind.End, -1, null, default, default, null);

        internal static ReplayRecord ForBundle(TurnBundle bundle) => new ReplayRecord(ReplayRecordKind.Bundle, bundle.Turn, bundle, default, default, null);

        internal static ReplayRecord ForCheckpoint(StateChecksum checksum) => new ReplayRecord(ReplayRecordKind.Checkpoint, checksum.Turn, null, checksum, default, null);

        internal static ReplayRecord ForKeyframe(int turn, ReadOnlyMemory<byte> data) => new ReplayRecord(ReplayRecordKind.Keyframe, turn, null, default, data, null);

        internal static ReplayRecord ForFooter(ReplayFooter footer) => new ReplayRecord(ReplayRecordKind.Footer, -1, null, default, default, footer);

        internal static ReplayRecord ForSignature(ReadOnlyMemory<byte> signature) => new ReplayRecord(ReplayRecordKind.Signature, -1, null, default, signature, null);
    }
}
