using System.Collections.Generic;

namespace BoxBox.Core.Pit
{
    /// <summary>Pit stop record for one car.</summary>
    public sealed class PitInfo
    {
        /// <summary>Pit lane visits seen since tracking started.</summary>
        public int Stops { get; internal set; }

        /// <summary>Time spent in the pit lane on the last completed visit, in seconds.</summary>
        public double? LastPitLaneSec { get; internal set; }

        /// <summary>Session time when the car entered the pit lane, while it is still there.</summary>
        public double? EnteredAtSec { get; internal set; }

        public bool InPitLane => EnteredAtSec != null;

        /// <summary>Seconds since pit entry, while the car is in the pit lane.</summary>
        public double? ElapsedSec(double sessionTimeSec) =>
            EnteredAtSec == null ? (double?)null : sessionTimeSec - EnteredAtSec.Value;
    }

    /// <summary>
    /// Times pit lane visits for every car from the "in pit lane" flag.
    /// Visits that started before tracking began are not counted, because their start is unknown.
    /// </summary>
    public sealed class PitLaneTracker
    {
        private readonly Dictionary<string, PitInfo> _cars = new Dictionary<string, PitInfo>();
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly HashSet<string> _untracked = new HashSet<string>();

        public void Update(string carId, bool inPitLane, double sessionTimeSec)
        {
            if (!_cars.TryGetValue(carId, out var info))
            {
                info = new PitInfo();
                _cars[carId] = info;
            }

            var firstSight = _seen.Add(carId);

            if (_untracked.Contains(carId))
            {
                // The car was already in the pit lane when we first saw it: wait until it leaves.
                if (!inPitLane) _untracked.Remove(carId);
                return;
            }

            if (inPitLane && info.EnteredAtSec == null)
            {
                if (firstSight) _untracked.Add(carId);
                else info.EnteredAtSec = sessionTimeSec;
            }
            else if (!inPitLane && info.EnteredAtSec != null)
            {
                info.LastPitLaneSec = sessionTimeSec - info.EnteredAtSec.Value;
                info.Stops++;
                info.EnteredAtSec = null;
            }
        }

        public PitInfo Get(string carId) =>
            _cars.TryGetValue(carId, out var info) ? info : new PitInfo();

        public void Reset()
        {
            _cars.Clear();
            _seen.Clear();
            _untracked.Clear();
        }
    }
}
