using System;
using CKN.Sdk.Primitives;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>
    /// The commands one player sends to the relay for one target turn. The player slot is never part of the wire format:
    /// the relay takes it from the authenticated connection, so a client cannot speak for another slot.
    /// </summary>
    public sealed class CommandBatch
    {
        private readonly CommandEnvelope[] _commands;

        /// <summary>Creates a batch and checks its structural invariants.</summary>
        /// <param name="playerSlot">Sender slot.</param>
        /// <param name="targetTurn">Turn the commands are meant for (≥ 0).</param>
        /// <param name="commands">Commands; each must carry <paramref name="playerSlot"/> and <paramref name="targetTurn"/>, with strictly increasing sequence numbers.</param>
        /// <exception cref="ArgumentException">The commands are inconsistent with the batch.</exception>
        public CommandBatch(byte playerSlot, int targetTurn, ReadOnlySpan<CommandEnvelope> commands)
        {
            Guard.NotNegative(targetTurn, nameof(targetTurn));
            for (int i = 0; i < commands.Length; i++)
            {
                if (commands[i].PlayerSlot != playerSlot || commands[i].TargetTurn != targetTurn)
                {
                    throw new ArgumentException("Every command must carry the batch's player slot and target turn.", nameof(commands));
                }

                if (i > 0 && commands[i].Sequence <= commands[i - 1].Sequence)
                {
                    throw new ArgumentException("Sequence numbers must be strictly increasing.", nameof(commands));
                }
            }

            PlayerSlot = playerSlot;
            TargetTurn = targetTurn;
            _commands = commands.ToArray();
        }

        private CommandBatch(byte playerSlot, int targetTurn, CommandEnvelope[] ownedCommands)
        {
            PlayerSlot = playerSlot;
            TargetTurn = targetTurn;
            _commands = ownedCommands;
        }

        /// <summary>Sender slot (assigned by the relay connection, not read from the wire).</summary>
        public byte PlayerSlot { get; }

        /// <summary>Turn the commands are meant for.</summary>
        public int TargetTurn { get; }

        /// <summary>Number of commands (0 is valid: an empty batch tells the relay the player is ready for the turn).</summary>
        public int Count => _commands.Length;

        /// <summary>Command at <paramref name="index"/>.</summary>
        public CommandEnvelope this[int index] => _commands[index];

        /// <summary>All commands in sequence order.</summary>
        public ReadOnlySpan<CommandEnvelope> AsSpan() => _commands;

        /// <summary>Lowest sequence number, or <c>null</c> for an empty batch.</summary>
        public uint? FirstSequence => _commands.Length == 0 ? (uint?)null : _commands[0].Sequence;

        /// <summary>Highest sequence number, or <c>null</c> for an empty batch.</summary>
        public uint? LastSequence => _commands.Length == 0 ? (uint?)null : _commands[_commands.Length - 1].Sequence;

        /// <summary>Wraps an array the decoder already validated; the caller gives up ownership.</summary>
        internal static CommandBatch FromValidated(byte playerSlot, int targetTurn, CommandEnvelope[] ownedCommands) =>
            new CommandBatch(playerSlot, targetTurn, ownedCommands);
    }
}
