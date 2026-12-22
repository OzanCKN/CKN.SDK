using System.Diagnostics.CodeAnalysis;
using CKN.Sdk.Primitives;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>
    /// Client-side window of received bundles. The simulation advances only when the bundle for <see cref="NextTurn"/> is
    /// present; bundles may arrive out of order, retransmitted or (from a tampered relay) conflicting. Memory is fixed:
    /// one slot per turn inside the window.
    /// </summary>
    public sealed class TurnBuffer
    {
        private readonly TurnBundle?[] _ring;

        /// <summary>Creates a buffer that expects <paramref name="firstTurn"/> next.</summary>
        /// <param name="firstTurn">First turn to execute (≥ 0).</param>
        /// <param name="capacity">Window size in turns (use <see cref="LockstepLimits.MaxTurnWindow"/>).</param>
        public TurnBuffer(int firstTurn = 0, int capacity = 16)
        {
            NextTurn = Guard.NotNegative(firstTurn, nameof(firstTurn));
            _ring = new TurnBundle?[Guard.InRange(capacity, 1, 1024, nameof(capacity))];
        }

        /// <summary>Next turn the simulation needs.</summary>
        public int NextTurn { get; private set; }

        /// <summary>Window size in turns.</summary>
        public int Capacity => _ring.Length;

        /// <summary>Number of bundles held.</summary>
        public int BufferedCount { get; private set; }

        /// <summary>True when the bundle for <see cref="NextTurn"/> is available.</summary>
        public bool HasNext => _ring[NextTurn % _ring.Length] != null;

        /// <summary>
        /// Stores a bundle. Returns <see cref="LockstepError.StaleTurn"/> for an already executed turn (harmless),
        /// <see cref="LockstepError.TurnOutOfWindow"/> for a turn beyond the window and
        /// <see cref="LockstepError.DuplicateConflict"/> when a different bundle for the same turn is already held — the latter
        /// can only come from a faulty or tampered relay. An identical retransmission returns <see cref="LockstepError.None"/>.
        /// </summary>
        public LockstepError TryAdd(TurnBundle bundle)
        {
            Guard.NotNull(bundle, nameof(bundle));
            if (bundle.Turn < NextTurn)
            {
                return LockstepError.StaleTurn;
            }

            if ((long)bundle.Turn >= (long)NextTurn + _ring.Length)
            {
                return LockstepError.TurnOutOfWindow;
            }

            int index = bundle.Turn % _ring.Length;
            TurnBundle? existing = _ring[index];
            if (existing != null)
            {
                return existing.ContentEquals(bundle) ? LockstepError.None : LockstepError.DuplicateConflict;
            }

            _ring[index] = bundle;
            BufferedCount++;
            return LockstepError.None;
        }

        /// <summary>Removes and returns the bundle for <see cref="NextTurn"/> and advances; false when it has not arrived yet.</summary>
        public bool TryTake([NotNullWhen(true)] out TurnBundle? bundle)
        {
            int index = NextTurn % _ring.Length;
            bundle = _ring[index];
            if (bundle == null)
            {
                return false;
            }

            _ring[index] = null;
            BufferedCount--;
            NextTurn++;
            return true;
        }
    }
}
