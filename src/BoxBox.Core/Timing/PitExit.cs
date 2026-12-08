using System;
using System.Collections.Generic;
using System.Linq;
using BoxBox.Core.Model;

namespace BoxBox.Core.Timing
{
    /// <summary>Where the pit loss in a prediction came from.</summary>
    public enum PitLossSource
    {
        /// <summary>The value from the settings.</summary>
        Default,

        /// <summary>Measured on this track in an earlier session.</summary>
        Saved,

        /// <summary>Measured from the player's stop in this session.</summary>
        Measured,
    }

    /// <summary>Where the player would rejoin if they pitted now.</summary>
    public sealed class PitExitPrediction
    {
        /// <summary>Predicted position in class after the stop.</summary>
        public int ClassPosition { get; internal set; }

        /// <summary>Time lost by the stop that the prediction uses, in seconds.</summary>
        public double LossSec { get; internal set; }

        /// <summary>Where the pit loss came from.</summary>
        public PitLossSource LossSource { get; internal set; }

        public string AheadNumber { get; internal set; } = "";

        /// <summary>Seconds the car ahead would lead the player by after the stop.</summary>
        public double? AheadGapSec { get; internal set; }

        public string BehindNumber { get; internal set; } = "";

        /// <summary>Seconds the player would lead the car behind by after the stop.</summary>
        public double? BehindGapSec { get; internal set; }

        /// <summary>Lap distance (0..1) where the player would be on track when rejoining, for the map.</summary>
        public double? MapPct { get; internal set; }
    }

    /// <summary>
    /// Predicts the position after a pit stop: every car in the class gets a "time behind the class leader";
    /// the player's grows by the pit loss, and the cars are sorted again.
    /// </summary>
    public static class PitExit
    {
        /// <param name="cars">All cars of this update.</param>
        /// <param name="lossSec">Time a stop costs compared with staying out.</param>
        /// <param name="lapTimeSec">Typical lap time, to turn laps into seconds.</param>
        public static PitExitPrediction? Predict(IReadOnlyList<CarSnapshot> cars, double lossSec, double? lapTimeSec, PitLossSource lossSource = PitLossSource.Default)
        {
            var player = cars.FirstOrDefault(c => c.IsPlayer);
            if (player == null || lapTimeSec == null || lapTimeSec <= 0 || lossSec <= 0) return null;

            var field = cars.Where(c => c.ClassName == player.ClassName).ToList();
            var leader = field
                .OrderByDescending(c => Progress(c))
                .First();
            var leaderProgress = Progress(leader);

            double Behind(CarSnapshot c)
            {
                var lapsBehind = leaderProgress - Progress(c);
                // Same lap as the leader: the sim's gap is better than distance times lap time.
                if (lapsBehind < 1 && c.GapToClassLeaderSec is double g && g >= 0) return g;
                return Math.Max(0, lapsBehind) * lapTimeSec.Value;
            }

            var playerAfter = Behind(player) + lossSec;
            var others = field
                .Where(c => !c.IsPlayer)
                .Select(c => (Car: c, Behind: Behind(c)))
                .OrderBy(x => x.Behind)
                .ToList();

            var ahead = others.LastOrDefault(x => x.Behind <= playerAfter);
            var behind = others.FirstOrDefault(x => x.Behind > playerAfter);
            var position = 1 + others.Count(x => x.Behind <= playerAfter);

            double? mapPct = null;
            if (player.LapDistPct is double pct)
            {
                var back = lossSec / lapTimeSec.Value;
                mapPct = ((pct - back) % 1 + 1) % 1;
            }

            return new PitExitPrediction
            {
                ClassPosition = position,
                LossSec = lossSec,
                LossSource = lossSource,
                AheadNumber = ahead.Car?.Number ?? "",
                AheadGapSec = ahead.Car == null ? (double?)null : playerAfter - ahead.Behind,
                BehindNumber = behind.Car?.Number ?? "",
                BehindGapSec = behind.Car == null ? (double?)null : behind.Behind - playerAfter,
                MapPct = mapPct,
            };
        }

        private static double Progress(CarSnapshot c) => c.CompletedLaps + Math.Min(Math.Max(c.LapDistPct ?? 0, 0), 0.9999);
    }

    /// <summary>
    /// Learns the pit loss from the player's own stops: the laps that touched the pit lane
    /// (in-lap and out-lap) minus the same number of typical laps.
    /// </summary>
    public sealed class PitLossLearner
    {
        private double? _lastSeen;
        private bool _pitThisLap;
        private double _sum;
        private int _laps;

        /// <summary>Last measured loss in seconds, or null before the first stop.</summary>
        public double? LossSec { get; private set; }

        /// <summary>Stops measured so far in this session; goes up by one with every new measurement.</summary>
        public int Measurements { get; private set; }

        /// <summary>Feed the player's last lap time, pit lane state and typical clean lap time.</summary>
        public void Update(double? lastLapSec, bool inPitLane, double? typicalLapSec)
        {
            if (inPitLane) _pitThisLap = true;
            if (lastLapSec == null || lastLapSec <= 0) return;
            if (_lastSeen == null)
            {
                _lastSeen = lastLapSec;
                return;
            }

            if (lastLapSec.Value == _lastSeen.Value) return;
            _lastSeen = lastLapSec;

            if (_pitThisLap)
            {
                _sum += lastLapSec.Value;
                _laps++;
            }
            else if (_laps > 0)
            {
                if (typicalLapSec is double typical && typical > 0)
                {
                    var loss = _sum - _laps * typical;
                    // Ignore nonsense such as a tow or a drive-through counted twice.
                    if (loss > 5 && loss < 300)
                    {
                        LossSec = loss;
                        Measurements++;
                    }
                }

                _sum = 0;
                _laps = 0;
            }

            _pitThisLap = inPitLane;
        }

        public void Reset()
        {
            _lastSeen = null;
            _pitThisLap = false;
            _sum = 0;
            _laps = 0;
            LossSec = null;
            Measurements = 0;
        }
    }
}
