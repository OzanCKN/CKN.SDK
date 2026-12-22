using System;
using System.Collections.Generic;
using CKN.Sdk.Primitives;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>
    /// Relay-side checksum comparison. Every K turns (baseline 10) each client reports its state hash; in
    /// <see cref="ChecksumMode.Authoritative"/> mode the validator's hash is the reference, in
    /// <see cref="ChecksumMode.Majority"/> mode a strict majority of connected clients is. Reports may arrive in any order.
    /// Memory is fixed: a ring of checkpoints and a bounded event queue.
    /// </summary>
    /// <remarks>
    /// A desync event starts the desync procedure (snapshot download, fast-forward) and is an integrity signal; hosts flag
    /// sessions whose <see cref="GetDesyncCount"/> keeps growing. The class is not thread-safe.
    /// </remarks>
    public sealed class DesyncDetector
    {
        /// <summary>Largest number of undelivered events kept; older events are dropped and counted.</summary>
        public const int MaxQueuedEvents = 4096;

        private readonly Checkpoint[] _ring;
        private readonly bool[] _connected;
        private readonly int[] _desyncCounts;
        private readonly Queue<DesyncEvent> _events = new Queue<DesyncEvent>();
        private long _newestIndex = -1;

        /// <summary>Creates a detector.</summary>
        /// <param name="playerCount">Number of client slots.</param>
        /// <param name="mode">Reference source.</param>
        /// <param name="checksumInterval">Turns between checkpoints (K).</param>
        /// <param name="windowCheckpoints">Checkpoints kept open; older reports are stale.</param>
        public DesyncDetector(int playerCount, ChecksumMode mode = ChecksumMode.Authoritative, int checksumInterval = 10, int windowCheckpoints = 32)
        {
            PlayerCount = Guard.InRange(playerCount, 1, 255, nameof(playerCount));
            if (mode != ChecksumMode.Authoritative && mode != ChecksumMode.Majority)
            {
                throw new ArgumentOutOfRangeException(nameof(mode));
            }

            Mode = mode;
            ChecksumInterval = Guard.InRange(checksumInterval, 1, 100000, nameof(checksumInterval));
            _ring = new Checkpoint[Guard.InRange(windowCheckpoints, 1, 4096, nameof(windowCheckpoints))];
            for (int i = 0; i < _ring.Length; i++)
            {
                _ring[i] = new Checkpoint(playerCount);
            }

            _connected = new bool[playerCount];
            _desyncCounts = new int[playerCount];
            for (int i = 0; i < playerCount; i++)
            {
                _connected[i] = true;
            }
        }

        /// <summary>Number of client slots.</summary>
        public int PlayerCount { get; }

        /// <summary>Reference source.</summary>
        public ChecksumMode Mode { get; }

        /// <summary>Turns between checkpoints.</summary>
        public int ChecksumInterval { get; }

        /// <summary>Events waiting in the queue.</summary>
        public int PendingEventCount => _events.Count;

        /// <summary>Events dropped because the queue was full.</summary>
        public long DroppedEventCount { get; private set; }

        /// <summary>Marks a client connected or disconnected; majority mode only waits for connected clients.</summary>
        public void SetConnected(byte playerSlot, bool connected)
        {
            Guard.InRange(playerSlot, 0, PlayerCount - 1, nameof(playerSlot));
            _connected[playerSlot] = connected;
        }

        /// <summary>Number of desync events raised for a client.</summary>
        public int GetDesyncCount(byte playerSlot)
        {
            Guard.InRange(playerSlot, 0, PlayerCount - 1, nameof(playerSlot));
            return _desyncCounts[playerSlot];
        }

        /// <summary>Records a client's hash for a checkpoint turn.</summary>
        /// <returns>
        /// <see cref="LockstepError.None"/>, or why the report was rejected: invalid slot, a turn that is not a checkpoint,
        /// a stale or far-future checkpoint, or a second different hash for the same checkpoint.
        /// </returns>
        public LockstepError ReportClient(byte playerSlot, int turn, ulong hash)
        {
            if (playerSlot >= PlayerCount)
            {
                return LockstepError.InvalidSlot;
            }

            LockstepError error = GetCheckpoint(turn, out Checkpoint? checkpoint);
            if (error != LockstepError.None)
            {
                return error;
            }

            if (checkpoint!.Reported[playerSlot])
            {
                return checkpoint.ClientHash[playerSlot] == hash ? LockstepError.None : LockstepError.DuplicateConflict;
            }

            checkpoint.Reported[playerSlot] = true;
            checkpoint.ClientHash[playerSlot] = hash;
            if (Mode == ChecksumMode.Authoritative)
            {
                if (checkpoint.HasAuthoritative)
                {
                    CompareWithAuthoritative(checkpoint, playerSlot);
                }
            }
            else
            {
                ResolveMajority(checkpoint, force: false);
            }

            return LockstepError.None;
        }

        /// <summary>Records the validator's hash for a checkpoint turn (authoritative mode only).</summary>
        /// <exception cref="InvalidOperationException">The detector runs in majority mode.</exception>
        public LockstepError ReportAuthoritative(int turn, ulong hash)
        {
            if (Mode != ChecksumMode.Authoritative)
            {
                throw new InvalidOperationException("Authoritative hashes are only used in ChecksumMode.Authoritative.");
            }

            LockstepError error = GetCheckpoint(turn, out Checkpoint? checkpoint);
            if (error != LockstepError.None)
            {
                return error;
            }

            if (checkpoint!.HasAuthoritative)
            {
                return checkpoint.Authoritative == hash ? LockstepError.None : LockstepError.DuplicateConflict;
            }

            checkpoint.HasAuthoritative = true;
            checkpoint.Authoritative = hash;
            for (int slot = 0; slot < PlayerCount; slot++)
            {
                if (checkpoint.Reported[slot])
                {
                    CompareWithAuthoritative(checkpoint, (byte)slot);
                }
            }

            return LockstepError.None;
        }

        /// <summary>Takes the oldest undelivered desync event.</summary>
        public bool TryDequeue(out DesyncEvent desync)
        {
            if (_events.Count == 0)
            {
                desync = default;
                return false;
            }

            desync = _events.Dequeue();
            return true;
        }

        private LockstepError GetCheckpoint(int turn, out Checkpoint? checkpoint)
        {
            checkpoint = null;
            if (turn < 0 || turn % ChecksumInterval != 0)
            {
                return LockstepError.InvalidTurn;
            }

            long index = turn / ChecksumInterval;
            if (_newestIndex >= 0)
            {
                if (index <= _newestIndex - _ring.Length)
                {
                    return LockstepError.StaleTurn;
                }

                if (index > _newestIndex + _ring.Length)
                {
                    return LockstepError.TurnOutOfWindow;
                }
            }

            if (index > _newestIndex)
            {
                _newestIndex = index;
            }

            Checkpoint entry = _ring[(int)(index % _ring.Length)];
            if (entry.Index != index)
            {
                if (Mode == ChecksumMode.Majority && entry.Index >= 0)
                {
                    // A withheld report must not hide a desync: evaluate the evicted checkpoint with what arrived.
                    ResolveMajority(entry, force: true);
                }

                entry.Reset(index, turn);
            }

            checkpoint = entry;
            return LockstepError.None;
        }

        private void CompareWithAuthoritative(Checkpoint checkpoint, byte slot)
        {
            ulong reported = checkpoint.ClientHash[slot];
            if (reported != checkpoint.Authoritative)
            {
                Raise(new DesyncEvent(checkpoint.Turn, slot, reported, checkpoint.Authoritative, true));
            }
        }

        private void ResolveMajority(Checkpoint checkpoint, bool force)
        {
            if (checkpoint.Resolved)
            {
                return;
            }

            int reportedCount = 0;
            for (int slot = 0; slot < PlayerCount; slot++)
            {
                if (checkpoint.Reported[slot])
                {
                    reportedCount++;
                }
                else if (_connected[slot] && !force)
                {
                    return;
                }
            }

            checkpoint.Resolved = true;
            if (reportedCount == 0)
            {
                return;
            }

            // O(n²) over at most 255 slots, once per checkpoint: simpler and allocation-free compared to grouping.
            bool hasMajority = false;
            ulong majority = 0;
            for (int slot = 0; slot < PlayerCount && !hasMajority; slot++)
            {
                if (!checkpoint.Reported[slot])
                {
                    continue;
                }

                int agreeing = 0;
                for (int other = 0; other < PlayerCount; other++)
                {
                    if (checkpoint.Reported[other] && checkpoint.ClientHash[other] == checkpoint.ClientHash[slot])
                    {
                        agreeing++;
                    }
                }

                if (agreeing * 2 > reportedCount)
                {
                    hasMajority = true;
                    majority = checkpoint.ClientHash[slot];
                }
            }

            for (int slot = 0; slot < PlayerCount; slot++)
            {
                if (checkpoint.Reported[slot] && (!hasMajority || checkpoint.ClientHash[slot] != majority))
                {
                    Raise(new DesyncEvent(checkpoint.Turn, (byte)slot, checkpoint.ClientHash[slot], majority, hasMajority));
                }
            }
        }

        private void Raise(DesyncEvent desync)
        {
            _desyncCounts[desync.PlayerSlot]++;
            if (_events.Count >= MaxQueuedEvents)
            {
                _events.Dequeue();
                DroppedEventCount++;
            }

            _events.Enqueue(desync);
        }

        private sealed class Checkpoint
        {
            public Checkpoint(int playerCount)
            {
                ClientHash = new ulong[playerCount];
                Reported = new bool[playerCount];
                Index = -1;
            }

            public long Index { get; private set; }

            public int Turn { get; private set; }

            public ulong[] ClientHash { get; }

            public bool[] Reported { get; }

            public bool HasAuthoritative { get; set; }

            public ulong Authoritative { get; set; }

            public bool Resolved { get; set; }

            public void Reset(long index, int turn)
            {
                Index = index;
                Turn = turn;
                Array.Clear(ClientHash, 0, ClientHash.Length);
                Array.Clear(Reported, 0, Reported.Length);
                HasAuthoritative = false;
                Authoritative = 0;
                Resolved = false;
            }
        }
    }
}
