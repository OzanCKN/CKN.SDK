using System;
using CKN.Sdk.Primitives;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>
    /// Everything that happens in one turn: the relay's final, canonically ordered command set plus the input delay
    /// clients apply from this turn on. The ordered stream of bundles is the match: every client, the validator and the
    /// replay execute exactly these bytes.
    /// </summary>
    public sealed class TurnBundle
    {
        private readonly CommandEnvelope[] _commands;

        /// <summary>Creates a bundle and checks its structural invariants.</summary>
        /// <param name="turn">Turn number (≥ 0).</param>
        /// <param name="inputDelay">Input delay in turns announced with this bundle (1–255).</param>
        /// <param name="commands">Commands in canonical order: by slot, then strictly increasing sequence; each must target <paramref name="turn"/>.</param>
        /// <exception cref="ArgumentException">The commands are not canonical or target another turn.</exception>
        public TurnBundle(int turn, int inputDelay, ReadOnlySpan<CommandEnvelope> commands)
        {
            Guard.NotNegative(turn, nameof(turn));
            Guard.InRange(inputDelay, 1, 255, nameof(inputDelay));
            for (int i = 0; i < commands.Length; i++)
            {
                if (commands[i].TargetTurn != turn)
                {
                    throw new ArgumentException("Every command must target the bundle's turn.", nameof(commands));
                }

                if (i > 0 && CommandEnvelope.CompareCanonical(commands[i - 1], commands[i]) >= 0)
                {
                    throw new ArgumentException("Commands must be in canonical (slot, sequence) order without duplicates.", nameof(commands));
                }
            }

            Turn = turn;
            InputDelay = inputDelay;
            _commands = commands.ToArray();
        }

        private TurnBundle(int turn, int inputDelay, CommandEnvelope[] ownedCommands)
        {
            Turn = turn;
            InputDelay = inputDelay;
            _commands = ownedCommands;
        }

        /// <summary>Turn number.</summary>
        public int Turn { get; }

        /// <summary>Input delay in turns that clients use for commands issued after executing this turn.</summary>
        public int InputDelay { get; }

        /// <summary>Number of commands.</summary>
        public int Count => _commands.Length;

        /// <summary>Command at <paramref name="index"/>.</summary>
        public CommandEnvelope this[int index] => _commands[index];

        /// <summary>All commands in canonical order.</summary>
        public ReadOnlySpan<CommandEnvelope> AsSpan() => _commands;

        /// <summary>Wraps an array that is already canonical (decoder or collector output); the caller gives up ownership.</summary>
        internal static TurnBundle FromValidated(int turn, int inputDelay, CommandEnvelope[] ownedCommands) =>
            new TurnBundle(turn, inputDelay, ownedCommands);

        /// <summary>True when both bundles describe the same turn with identical content.</summary>
        public bool ContentEquals(TurnBundle? other)
        {
            if (other is null || other.Turn != Turn || other.InputDelay != InputDelay || other._commands.Length != _commands.Length)
            {
                return false;
            }

            for (int i = 0; i < _commands.Length; i++)
            {
                if (!_commands[i].Equals(other._commands[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
