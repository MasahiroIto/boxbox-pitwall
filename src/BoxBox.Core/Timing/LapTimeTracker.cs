using System.Collections.Generic;
using System.Linq;

namespace BoxBox.Core.Timing
{
    /// <summary>
    /// Typical lap time of the player: the median of recent laps that did not touch the pit lane.
    /// One slow lap (pit stop, spin, yellow) does not move it, unlike the last lap time.
    /// </summary>
    public sealed class LapTimeTracker
    {
        private readonly int _window;
        private readonly List<double> _laps = new List<double>();
        private double? _lastSeen;
        private bool _pitSinceLastLap;

        public LapTimeTracker(int window = 5)
        {
            _window = window;
        }

        /// <summary>Median of the recent clean laps, or null before the first one.</summary>
        public double? Typical
        {
            get
            {
                if (_laps.Count == 0) return null;
                var sorted = _laps.OrderBy(x => x).ToList();
                var mid = sorted.Count / 2;
                return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
            }
        }

        /// <summary>Feed the player's last lap time (it changes once per lap) and pit lane state.</summary>
        public void Update(double? lastLapSec, bool inPitLane)
        {
            if (inPitLane) _pitSinceLastLap = true;
            if (lastLapSec == null || lastLapSec <= 0) return;

            if (_lastSeen == null)
            {
                // The first value may be from before we started watching; only remember it.
                _lastSeen = lastLapSec;
                return;
            }

            if (lastLapSec.Value == _lastSeen.Value) return;
            _lastSeen = lastLapSec;

            if (!_pitSinceLastLap) _laps.Add(lastLapSec.Value);
            while (_laps.Count > _window) _laps.RemoveAt(0);
            _pitSinceLastLap = inPitLane;
        }

        public void Reset()
        {
            _laps.Clear();
            _lastSeen = null;
            _pitSinceLastLap = false;
        }
    }
}
