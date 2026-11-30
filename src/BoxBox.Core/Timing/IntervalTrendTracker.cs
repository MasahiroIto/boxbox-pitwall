using System.Collections.Generic;

namespace BoxBox.Core.Timing
{
    public enum IntervalTrend
    {
        Unknown,
        Closing,
        Stable,
        Opening,
    }

    /// <summary>
    /// Remembers each car's interval to the car ahead at every lap it completes,
    /// and says whether that interval is shrinking or growing over the last few laps.
    /// </summary>
    public sealed class IntervalTrendTracker
    {
        private readonly int _laps;
        private readonly double _thresholdPerLap;
        private readonly Dictionary<string, List<KeyValuePair<int, double>>> _history =
            new Dictionary<string, List<KeyValuePair<int, double>>>();

        /// <param name="laps">How many laps back to compare with.</param>
        /// <param name="thresholdPerLap">Change per lap, in seconds, below which the interval counts as stable.</param>
        public IntervalTrendTracker(int laps = 3, double thresholdPerLap = 0.05)
        {
            _laps = laps;
            _thresholdPerLap = thresholdPerLap;
        }

        /// <summary>Record the interval for a car; only the first value seen on each lap is kept.</summary>
        public void Record(string carId, int completedLaps, double? intervalSec)
        {
            if (intervalSec == null) return;
            if (!_history.TryGetValue(carId, out var list))
            {
                list = new List<KeyValuePair<int, double>>();
                _history[carId] = list;
            }

            if (list.Count > 0 && list[list.Count - 1].Key >= completedLaps) return;
            list.Add(new KeyValuePair<int, double>(completedLaps, intervalSec.Value));
            if (list.Count > _laps + 1) list.RemoveAt(0);
        }

        /// <summary>Average change per lap over the stored laps, negative when closing.</summary>
        public double? ChangePerLap(string carId)
        {
            if (!_history.TryGetValue(carId, out var list) || list.Count < 2) return null;
            var first = list[0];
            var last = list[list.Count - 1];
            var laps = last.Key - first.Key;
            if (laps <= 0) return null;
            return (last.Value - first.Value) / laps;
        }

        public IntervalTrend Trend(string carId)
        {
            var change = ChangePerLap(carId);
            if (change == null) return IntervalTrend.Unknown;
            if (change < -_thresholdPerLap) return IntervalTrend.Closing;
            if (change > _thresholdPerLap) return IntervalTrend.Opening;
            return IntervalTrend.Stable;
        }

        public void Reset() => _history.Clear();
    }
}
