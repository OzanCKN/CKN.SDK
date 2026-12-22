using System;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>Outcome of <see cref="TurnCollector.Submit"/>.</summary>
    public readonly struct SubmitResult : IEquatable<SubmitResult>
    {
        private SubmitResult(LockstepError error, int assignedTurn, bool reassigned)
        {
            Error = error;
            AssignedTurn = assignedTurn;
            Reassigned = reassigned;
        }

        /// <summary><see cref="LockstepError.None"/> when the batch was accepted.</summary>
        public LockstepError Error { get; }

        /// <summary>True when the batch was accepted.</summary>
        public bool IsAccepted => Error == LockstepError.None;

        /// <summary>Turn the commands were placed in (−1 when rejected).</summary>
        public int AssignedTurn { get; }

        /// <summary>True when the commands run on a later turn than requested (late arrival, full turn or ordering).</summary>
        public bool Reassigned { get; }

        /// <summary>Equality.</summary>
        public static bool operator ==(SubmitResult left, SubmitResult right) => left.Equals(right);

        /// <summary>Inequality.</summary>
        public static bool operator !=(SubmitResult left, SubmitResult right) => !left.Equals(right);

        /// <inheritdoc />
        public bool Equals(SubmitResult other) => Error == other.Error && AssignedTurn == other.AssignedTurn && Reassigned == other.Reassigned;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is SubmitResult other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked(((int)Error * 397) ^ AssignedTurn ^ (Reassigned ? 0x40000000 : 0));

        internal static SubmitResult Accepted(int turn, bool reassigned) => new SubmitResult(LockstepError.None, turn, reassigned);

        internal static SubmitResult Rejected(LockstepError error) => new SubmitResult(error, -1, false);
    }
}
