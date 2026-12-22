using CKN.Sdk.Primitives;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>
    /// Picks the smallest input delay that lets the slowest player's commands reach the relay before their turn closes,
    /// using integer RFC 6298 estimators (smoothed RTT and RTT variance) per player.
    /// </summary>
    /// <remarks>
    /// <para>A command issued while executing turn N targets N + D. It reaches the relay about one round trip after the relay
    /// closed turn N, and turn N + D closes D turn lengths after turn N. So the requirement is
    /// <c>D × turnLength ≥ SRTT + 4 × RTTVAR + safetyMargin</c> for the worst player, clamped to [min, max].</para>
    /// <para>Increases apply at the next evaluation (stalls are worse than delay). Decreases wait until the lower value was
    /// sufficient for <c>decreaseAfterEvaluations</c> consecutive evaluations and then step down by one turn, so the turn a
    /// client targets never goes backwards (target = N + D grows by at least 0 per turn).</para>
    /// </remarks>
    public sealed class AdaptiveInputDelayPolicy : IInputDelayPolicy
    {
        private const int MaxRoundTripMilliseconds = 10000;
        private readonly int _turnMilliseconds;
        private readonly int _minDelay;
        private readonly int _maxDelay;
        private readonly int _safetyMarginMilliseconds;
        private readonly int _decreaseAfterEvaluations;
        private readonly int[] _smoothedRttTimes8;
        private readonly int[] _rttVarianceTimes4;
        private readonly bool[] _hasSample;
        private int _evaluationsBelow;

        /// <summary>Creates a policy. Defaults follow the CKN Strategy baseline: 100 ms turns, delay 2–4 turns.</summary>
        /// <param name="playerCount">Number of player slots.</param>
        /// <param name="turnMilliseconds">Turn length.</param>
        /// <param name="minDelay">Smallest delay in turns.</param>
        /// <param name="maxDelay">Largest delay in turns.</param>
        /// <param name="safetyMarginMilliseconds">Extra time for relay processing and scheduling noise.</param>
        /// <param name="decreaseAfterEvaluations">Consecutive evaluations a lower delay must suffice before stepping down.</param>
        /// <param name="initialDelay">Delay before any measurement; defaults to <paramref name="maxDelay"/> (never stall at start).</param>
        public AdaptiveInputDelayPolicy(
            int playerCount,
            int turnMilliseconds = 100,
            int minDelay = 2,
            int maxDelay = 4,
            int safetyMarginMilliseconds = 20,
            int decreaseAfterEvaluations = 30,
            int? initialDelay = null)
        {
            Guard.InRange(playerCount, 1, 255, nameof(playerCount));
            _turnMilliseconds = Guard.InRange(turnMilliseconds, 1, 10000, nameof(turnMilliseconds));
            _minDelay = Guard.InRange(minDelay, 1, 255, nameof(minDelay));
            _maxDelay = Guard.InRange(maxDelay, minDelay, 255, nameof(maxDelay));
            _safetyMarginMilliseconds = Guard.InRange(safetyMarginMilliseconds, 0, 10000, nameof(safetyMarginMilliseconds));
            _decreaseAfterEvaluations = Guard.InRange(decreaseAfterEvaluations, 1, 100000, nameof(decreaseAfterEvaluations));
            CurrentDelay = Guard.InRange(initialDelay ?? maxDelay, minDelay, maxDelay, nameof(initialDelay));
            _smoothedRttTimes8 = new int[playerCount];
            _rttVarianceTimes4 = new int[playerCount];
            _hasSample = new bool[playerCount];
        }

        /// <inheritdoc />
        public int CurrentDelay { get; private set; }

        /// <inheritdoc />
        /// <remarks>Negative samples are ignored; samples above 10 s are clamped so one outlier cannot overflow the estimator.</remarks>
        public void ReportRoundTrip(byte playerSlot, int roundTripMilliseconds)
        {
            Guard.InRange(playerSlot, 0, _hasSample.Length - 1, nameof(playerSlot));
            if (roundTripMilliseconds < 0)
            {
                return;
            }

            int sample = roundTripMilliseconds > MaxRoundTripMilliseconds ? MaxRoundTripMilliseconds : roundTripMilliseconds;
            if (!_hasSample[playerSlot])
            {
                // RFC 6298 §2.2: SRTT = R, RTTVAR = R / 2.
                _smoothedRttTimes8[playerSlot] = sample << 3;
                _rttVarianceTimes4[playerSlot] = (sample >> 1) << 2;
                _hasSample[playerSlot] = true;
                return;
            }

            // Jacobson/Karels in scaled integers: SRTT += (R − SRTT) / 8, RTTVAR += (|R − SRTT| − RTTVAR) / 4.
            int delta = sample - (_smoothedRttTimes8[playerSlot] >> 3);
            _smoothedRttTimes8[playerSlot] += delta;
            if (delta < 0)
            {
                delta = -delta;
            }

            _rttVarianceTimes4[playerSlot] += delta - (_rttVarianceTimes4[playerSlot] >> 2);
        }

        /// <inheritdoc />
        public void ResetPlayer(byte playerSlot)
        {
            Guard.InRange(playerSlot, 0, _hasSample.Length - 1, nameof(playerSlot));
            _hasSample[playerSlot] = false;
            _smoothedRttTimes8[playerSlot] = 0;
            _rttVarianceTimes4[playerSlot] = 0;
        }

        /// <summary>Time budget the slowest player needs, in milliseconds (−1 without measurements).</summary>
        public int RequiredMilliseconds
        {
            get
            {
                int worst = -1;
                for (int i = 0; i < _hasSample.Length; i++)
                {
                    if (!_hasSample[i])
                    {
                        continue;
                    }

                    int required = (_smoothedRttTimes8[i] >> 3) + _rttVarianceTimes4[i] + _safetyMarginMilliseconds;
                    if (required > worst)
                    {
                        worst = required;
                    }
                }

                return worst;
            }
        }

        /// <inheritdoc />
        public int Evaluate()
        {
            int requiredMilliseconds = RequiredMilliseconds;
            if (requiredMilliseconds < 0)
            {
                _evaluationsBelow = 0;
                return CurrentDelay;
            }

            int required = (requiredMilliseconds + _turnMilliseconds - 1) / _turnMilliseconds;
            required = required < _minDelay ? _minDelay : (required > _maxDelay ? _maxDelay : required);
            if (required > CurrentDelay)
            {
                CurrentDelay = required;
                _evaluationsBelow = 0;
            }
            else if (required < CurrentDelay)
            {
                if (++_evaluationsBelow >= _decreaseAfterEvaluations)
                {
                    CurrentDelay--;
                    _evaluationsBelow = 0;
                }
            }
            else
            {
                _evaluationsBelow = 0;
            }

            return CurrentDelay;
        }
    }
}
