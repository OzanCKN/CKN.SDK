namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>Chooses the input delay (in turns) the relay announces with each bundle.</summary>
    public interface IInputDelayPolicy
    {
        /// <summary>Delay currently in effect.</summary>
        int CurrentDelay { get; }

        /// <summary>Feeds one round-trip measurement for a player (from relay pings).</summary>
        void ReportRoundTrip(byte playerSlot, int roundTripMilliseconds);

        /// <summary>Forgets a player's measurements (disconnect).</summary>
        void ResetPlayer(byte playerSlot);

        /// <summary>Called once per closed turn; returns the delay to announce with the next bundle.</summary>
        int Evaluate();
    }
}
