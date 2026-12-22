using System;
using System.Collections.Generic;
using CKN.Sdk.Primitives;
using CKN.Sdk.Primitives.Collections;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>
    /// Relay-side sequencer. It receives client batches, enforces size, rate, sequence and turn-window rules, assigns
    /// commands to turns and closes turns into canonical bundles. It reads no clock: the host closes the open turn when
    /// <see cref="IsOpenTurnReady"/> becomes true or when its turn deadline passes (missing players then simply have no
    /// commands in that turn, so one slow player cannot stall everyone).
    /// </summary>
    /// <remarks>
    /// <para>Guarantees: a player's commands execute in sequence order (assigned turns never go backwards); a sequence
    /// number is accepted at most once per match (replayed packets are rejected); no bundle exceeds
    /// <see cref="LockstepLimits.MaxBundleBytes"/> (overflow is deferred to the next turn with room); memory is bounded by
    /// the turn window.</para>
    /// <para>The class is not thread-safe; a relay owns one instance per match on one logical thread.</para>
    /// </remarks>
    public sealed class TurnCollector
    {
        private readonly LockstepLimits _limits;
        private readonly PendingTurn[] _ring;
        private readonly ulong[] _nextSequence;
        private readonly int[] _lastAssignedTurn;
        private readonly int[] _tokens;
        private readonly bool[] _connected;
        private readonly int[] _violations;
        private int _inputDelay;

        /// <summary>Creates a collector.</summary>
        /// <param name="playerCount">Number of player slots in the match.</param>
        /// <param name="limits">Limits; <see cref="LockstepLimits.Default"/> when null.</param>
        /// <param name="firstTurn">First turn to collect.</param>
        /// <param name="inputDelay">Initial input delay announced in bundles.</param>
        public TurnCollector(int playerCount, LockstepLimits? limits = null, int firstTurn = 0, int inputDelay = 2)
        {
            _limits = limits ?? LockstepLimits.Default;
            PlayerCount = Guard.InRange(playerCount, 1, _limits.MaxPlayers, nameof(playerCount));
            OpenTurn = Guard.InRange(firstTurn, 0, int.MaxValue - (2 * _limits.MaxTurnWindow), nameof(firstTurn));
            _inputDelay = Guard.InRange(inputDelay, 1, MaxInputDelay, nameof(inputDelay));
            _ring = new PendingTurn[_limits.MaxTurnWindow];
            for (int turn = OpenTurn; turn < OpenTurn + _ring.Length; turn++)
            {
                _ring[turn % _ring.Length] = new PendingTurn(playerCount, turn);
            }

            _nextSequence = new ulong[playerCount];
            _lastAssignedTurn = new int[playerCount];
            _tokens = new int[playerCount];
            _connected = new bool[playerCount];
            _violations = new int[playerCount];
            for (int i = 0; i < playerCount; i++)
            {
                _tokens[i] = _limits.RateLimitBurstBytes;
                _connected[i] = true;
                _lastAssignedTurn[i] = -1;
            }
        }

        /// <summary>Number of player slots.</summary>
        public int PlayerCount { get; }

        /// <summary>Earliest turn that is not closed yet.</summary>
        public int OpenTurn { get; private set; }

        /// <summary>Largest input delay this collector accepts.</summary>
        public int MaxInputDelay => _limits.MaxTurnWindow < 255 ? _limits.MaxTurnWindow : 255;

        /// <summary>Input delay announced in the next closed bundle (1 … <see cref="MaxInputDelay"/>).</summary>
        public int InputDelay
        {
            get => _inputDelay;
            set => _inputDelay = Guard.InRange(value, 1, MaxInputDelay, nameof(value));
        }

        /// <summary>True when every connected player has sent a batch (possibly empty) for <see cref="OpenTurn"/>.</summary>
        public bool IsOpenTurnReady
        {
            get
            {
                PendingTurn pending = Slot(OpenTurn);
                for (int i = 0; i < PlayerCount; i++)
                {
                    if (_connected[i] && !pending.Ready[i])
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>Marks a slot connected or disconnected. Disconnected slots are not waited for and cannot submit.</summary>
        public void SetConnected(byte playerSlot, bool connected)
        {
            Guard.InRange(playerSlot, 0, PlayerCount - 1, nameof(playerSlot));
            _connected[playerSlot] = connected;
        }

        /// <summary>True when the slot is connected.</summary>
        public bool IsConnected(byte playerSlot) => playerSlot < PlayerCount && _connected[playerSlot];

        /// <summary>Number of integrity violations (malformed, oversized, replayed, rate-limited or out-of-window batches) by a slot.</summary>
        public int GetViolationCount(byte playerSlot)
        {
            Guard.InRange(playerSlot, 0, PlayerCount - 1, nameof(playerSlot));
            return _violations[playerSlot];
        }

        /// <summary>
        /// Validates a batch received on the authenticated connection of <paramref name="playerSlot"/> and assigns its
        /// commands to a turn. Rate budget is charged before decoding so floods of garbage are throttled too.
        /// </summary>
        public SubmitResult Submit(byte playerSlot, ReadOnlySpan<byte> batchBytes)
        {
            if (playerSlot >= PlayerCount)
            {
                return SubmitResult.Rejected(LockstepError.InvalidSlot);
            }

            if (!_connected[playerSlot])
            {
                return SubmitResult.Rejected(LockstepError.PlayerNotConnected);
            }

            if (batchBytes.Length > _limits.MaxBatchBytes)
            {
                return Violation(playerSlot, LockstepError.TooLarge);
            }

            if (batchBytes.Length > _tokens[playerSlot])
            {
                return Violation(playerSlot, LockstepError.RateLimited);
            }

            _tokens[playerSlot] -= batchBytes.Length;
            LockstepError error = LockstepCodec.TryDecode(playerSlot, batchBytes, _limits, out CommandBatch? batch);
            return error != LockstepError.None ? Violation(playerSlot, error) : Accept(batch!);
        }

        /// <summary>Closes <see cref="OpenTurn"/>, returns its canonical bundle and opens the next turn.</summary>
        /// <exception cref="InvalidOperationException">The turn counter is exhausted.</exception>
        public TurnBundle CloseTurn()
        {
            if (OpenTurn >= int.MaxValue - (2 * _ring.Length))
            {
                throw new InvalidOperationException("The turn counter is exhausted.");
            }

            PendingTurn pending = Slot(OpenTurn);
            CommandEnvelope[] commands = pending.Commands.Count == 0 ? Array.Empty<CommandEnvelope>() : pending.Commands.ToArray();
            StableSort.Sort<CommandEnvelope>(commands, CommandEnvelope.CompareCanonical);
            TurnBundle bundle = TurnBundle.FromValidated(OpenTurn, _inputDelay, commands);

            pending.Reset(OpenTurn + _ring.Length);
            OpenTurn++;
            for (int i = 0; i < PlayerCount; i++)
            {
                int refilled = _tokens[i] + _limits.RateLimitBytesPerTurn;
                _tokens[i] = refilled > _limits.RateLimitBurstBytes ? _limits.RateLimitBurstBytes : refilled;
            }

            return bundle;
        }

        private SubmitResult Accept(CommandBatch batch)
        {
            byte slot = batch.PlayerSlot;
            int target = batch.TargetTurn;
            long windowEnd = (long)OpenTurn + _ring.Length;
            if (target >= windowEnd)
            {
                return Violation(slot, LockstepError.TurnOutOfWindow);
            }

            if (batch.Count > 0 && batch.FirstSequence!.Value < _nextSequence[slot])
            {
                return Violation(slot, LockstepError.SequenceNotIncreasing);
            }

            int start = target < OpenTurn ? OpenTurn : target;
            if (batch.Count > 0 && start < _lastAssignedTurn[slot])
            {
                start = _lastAssignedTurn[slot];
            }

            int bytes = 0;
            ReadOnlySpan<CommandEnvelope> commands = batch.AsSpan();
            for (int i = 0; i < commands.Length; i++)
            {
                bytes += LockstepCodec.GetBundleCommandLength(commands[i]);
            }

            int assigned = -1;
            for (long turn = start; turn < windowEnd; turn++)
            {
                PendingTurn candidate = Slot((int)turn);
                if (candidate.PerSlotCount[slot] + batch.Count <= _limits.MaxCommandsPerPlayerPerTurn &&
                    LockstepCodec.MaxBundleHeaderLength + candidate.CommandBytes + bytes <= _limits.MaxBundleBytes)
                {
                    assigned = (int)turn;
                    break;
                }
            }

            if (assigned < 0)
            {
                return SubmitResult.Rejected(LockstepError.TurnFull);
            }

            if (target >= OpenTurn)
            {
                Slot(target).Ready[slot] = true;
            }

            if (batch.Count > 0)
            {
                PendingTurn pending = Slot(assigned);
                for (int i = 0; i < commands.Length; i++)
                {
                    CommandEnvelope command = commands[i];
                    pending.Commands.Add(new CommandEnvelope(slot, command.Sequence, assigned, command.CommandType, command.Payload));
                }

                pending.PerSlotCount[slot] += batch.Count;
                pending.CommandBytes += bytes;
                _nextSequence[slot] = (ulong)batch.LastSequence!.Value + 1;
                _lastAssignedTurn[slot] = assigned;
            }

            return SubmitResult.Accepted(assigned, assigned != target);
        }

        private SubmitResult Violation(byte slot, LockstepError error)
        {
            _violations[slot]++;
            return SubmitResult.Rejected(error);
        }

        private PendingTurn Slot(int turn) => _ring[turn % _ring.Length];

        private sealed class PendingTurn
        {
            public PendingTurn(int playerCount, int turn)
            {
                PerSlotCount = new int[playerCount];
                Ready = new bool[playerCount];
                Turn = turn;
            }

            public int Turn { get; private set; }

            public List<CommandEnvelope> Commands { get; } = new List<CommandEnvelope>();

            public int[] PerSlotCount { get; }

            public bool[] Ready { get; }

            public int CommandBytes { get; set; }

            public void Reset(int turn)
            {
                Turn = turn;
                Commands.Clear();
                Array.Clear(PerSlotCount, 0, PerSlotCount.Length);
                Array.Clear(Ready, 0, Ready.Length);
                CommandBytes = 0;
            }
        }
    }
}
