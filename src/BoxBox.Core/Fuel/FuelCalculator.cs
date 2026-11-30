using System;
using System.Collections.Generic;
using System.Linq;

namespace BoxBox.Core.Fuel
{
    /// <summary>
    /// Works out fuel use per lap from the player's fuel level at each lap line.
    /// Laps that touched the pit lane, laps where fuel went up (refuelling, reset)
    /// and laps far away from the usual use are ignored.
    /// </summary>
    public sealed class FuelCalculator
    {
        private readonly int _window;
        private readonly Queue<double> _samples = new Queue<double>();
        private int _lastCompletedLaps = -1;
        private double _fuelAtLapStart;
        private bool _lapTouchedPitLane;

        /// <param name="window">How many recent valid laps the average uses.</param>
        public FuelCalculator(int window = 5)
        {
            if (window < 1) throw new ArgumentOutOfRangeException(nameof(window));
            _window = window;
        }

        /// <summary>Average litres per lap, or null until one valid lap is recorded.</summary>
        public double? AveragePerLap => _samples.Count == 0 ? (double?)null : _samples.Average();

        /// <summary>Number of laps currently in the average.</summary>
        public int SampleCount => _samples.Count;

        /// <summary>Fuel in the tank at the last update.</summary>
        public double CurrentFuel { get; private set; }

        /// <summary>Feed one update from the sim.</summary>
        public void Update(int completedLaps, double fuelLiters, bool inPitLane)
        {
            CurrentFuel = fuelLiters;
            if (inPitLane) _lapTouchedPitLane = true;

            if (_lastCompletedLaps < 0 || completedLaps < _lastCompletedLaps)
            {
                // First update, or the session restarted: start a fresh lap.
                StartLap(completedLaps, fuelLiters);
                return;
            }

            if (completedLaps == _lastCompletedLaps) return;

            // Only a single-lap step gives a clean per-lap number.
            if (completedLaps == _lastCompletedLaps + 1 && !_lapTouchedPitLane)
            {
                AddSample(_fuelAtLapStart - fuelLiters);
            }

            StartLap(completedLaps, fuelLiters);
            if (inPitLane) _lapTouchedPitLane = true;
        }

        /// <summary>Clear all history, for example when a new session starts.</summary>
        public void Reset()
        {
            _samples.Clear();
            _lastCompletedLaps = -1;
            _lapTouchedPitLane = false;
        }

        /// <summary>Laps the current fuel lasts at the average use.</summary>
        public double? LapsRemaining()
        {
            var avg = AveragePerLap;
            if (avg == null || avg <= 0) return null;
            return CurrentFuel / avg.Value;
        }

        /// <summary>Total litres needed to run the given number of laps.</summary>
        public double? FuelForLaps(double laps)
        {
            var avg = AveragePerLap;
            if (avg == null) return null;
            return Math.Max(0, laps) * avg.Value;
        }

        /// <summary>Litres to add on top of what is in the tank to run the given laps.</summary>
        public double? FuelToAddForLaps(double laps)
        {
            var need = FuelForLaps(laps);
            if (need == null) return null;
            return Math.Max(0, need.Value - CurrentFuel);
        }

        private void StartLap(int completedLaps, double fuelLiters)
        {
            _lastCompletedLaps = completedLaps;
            _fuelAtLapStart = fuelLiters;
            _lapTouchedPitLane = false;
        }

        private void AddSample(double used)
        {
            if (used <= 0) return; // refuelled or no data

            // Drop outliers once there is something to compare with
            // (for example a lap under yellow or a lap with a spin).
            if (_samples.Count >= 2)
            {
                var avg = _samples.Average();
                if (used > avg * 1.5 || used < avg * 0.5) return;
            }

            _samples.Enqueue(used);
            while (_samples.Count > _window) _samples.Dequeue();
        }

        /// <summary>
        /// Rough laps still to run in a timed race: whole laps that fit in the time left,
        /// plus the lap that is running when the clock reaches zero.
        /// </summary>
        public static double? EstimateLapsToGo(double? timeLeftSec, double? lapTimeSec, double currentLapFraction)
        {
            if (timeLeftSec == null || lapTimeSec == null || lapTimeSec <= 0) return null;
            if (timeLeftSec <= 0) return Math.Max(0, 1 - currentLapFraction);

            var lapsLeftInTime = timeLeftSec.Value / lapTimeSec.Value;
            var fraction = Math.Min(Math.Max(currentLapFraction, 0), 1);
            // The race ends at the first line crossing after the clock reaches zero,
            // so count up to the line after the zero point.
            return Math.Floor(lapsLeftInTime + fraction) + 1 - fraction;
        }
    }
}
