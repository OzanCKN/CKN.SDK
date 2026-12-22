namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>How <see cref="DesyncDetector"/> decides which hash is correct.</summary>
    public enum ChecksumMode
    {
        /// <summary>A trusted validator (server re-simulation) reports the expected hash; clients are compared with it.</summary>
        Authoritative = 0,

        /// <summary>No validator: once every connected client reported, a strict majority decides; without one, all are flagged.</summary>
        Majority = 1,
    }
}
