using System;
using System.Collections.Generic;
using System.Linq;

namespace BoxBox.Core.Map
{
    /// <summary>A point of the track outline in the map's own flat frame.</summary>
    public struct MapPoint
    {
        public MapPoint(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double X { get; }
        public double Y { get; }
    }

    /// <summary>
    /// Track outline learned from one clean lap of the player, stored as points at even
    /// steps of lap distance. Any car can then be placed from its lap distance alone,
    /// which is all iRacing gives for other cars.
    ///
    /// A lap is used when it starts and ends at the line, stays out of the pit lane and
    /// has no jumps (tow, reset). Positions from dead reckoning drift a little, so the
    /// gap between the end and the start is spread back over the lap.
    /// </summary>
    public sealed class TrackMap
    {
        /// <summary>Points in a finished map.</summary>
        public const int Resolution = 400;

        private readonly List<(double Pct, double X, double Y)> _lap = new List<(double, double, double)>();
        private bool _lapValid;
        private double? _lastPct;
        private MapPoint[]? _points;

        /// <summary>True once an outline is available.</summary>
        public bool IsReady => _points != null;

        /// <summary>True when the outline was learned in this session rather than loaded.</summary>
        public bool RecordedNow { get; private set; }

        /// <summary>The outline, <see cref="Resolution"/> points from the line round the lap. Empty until ready.</summary>
        public IReadOnlyList<MapPoint> Points => _points ?? Array.Empty<MapPoint>();

        /// <summary>Progress of the lap being recorded, 0..1, while no map is ready.</summary>
        public double RecordingProgress => _points != null || !_lapValid || _lastPct == null ? 0 : _lastPct.Value;

        /// <summary>Use a saved outline. Ignored when the point count is wrong.</summary>
        public void Load(IReadOnlyList<MapPoint> points)
        {
            if (points == null || points.Count != Resolution) return;
            _points = points.ToArray();
            RecordedNow = false;
        }

        public void Reset()
        {
            _points = null;
            _lap.Clear();
            _lapValid = false;
            _lastPct = null;
            RecordedNow = false;
        }

        /// <summary>Feed the player's lap distance (0..1) and position. Does nothing once a map is ready.</summary>
        public void Feed(double pct, double x, double y, bool inPitLane)
        {
            if (_points != null) return;
            if (double.IsNaN(pct) || double.IsNaN(x) || double.IsNaN(y)) return;

            var last = _lastPct;
            _lastPct = pct;

            if (last != null && last.Value > 0.9 && pct < 0.1)
            {
                // Crossed the line: finish the lap in progress, then start a new one.
                if (_lapValid && !inPitLane) TryFinish(x, y, pct);
                _lap.Clear();
                _lapValid = !inPitLane;
                _lap.Add((pct, x, y));
                return;
            }

            if (!_lapValid) return;
            if (inPitLane || last == null || pct < last.Value - 0.01 || pct > last.Value + 0.05)
            {
                // Pit lane, going backwards or a jump: this lap cannot be used.
                _lapValid = false;
                _lap.Clear();
                return;
            }

            _lap.Add((pct, x, y));
        }

        /// <summary>Position on the outline for a lap distance (0..1). Null until ready.</summary>
        public MapPoint? PointAt(double pct)
        {
            if (_points == null || double.IsNaN(pct)) return null;
            pct -= Math.Floor(pct);
            var f = pct * Resolution;
            var i = (int)Math.Floor(f) % Resolution;
            var j = (i + 1) % Resolution;
            var t = f - Math.Floor(f);
            var a = _points[i];
            var b = _points[j];
            return new MapPoint(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        }

        private void TryFinish(double endX, double endY, double endPct)
        {
            if (_lap.Count < 50) return;

            // The sample just after the line closes the loop at pct 1 + endPct.
            var samples = new List<(double Pct, double X, double Y)>(_lap) { (1 + endPct, endX, endY) };

            // No big holes, or the shape would be guessed.
            for (var k = 1; k < samples.Count; k++)
            {
                if (samples[k].Pct - samples[k - 1].Pct > 0.02) return;
            }

            // Spread the closing error (start vs. one lap later) evenly over the lap.
            var first = samples[0];
            var lastS = samples[samples.Count - 1];
            var span = lastS.Pct - first.Pct;
            if (span < 0.98) return;
            var errX = lastS.X - first.X;
            var errY = lastS.Y - first.Y;
            for (var k = 0; k < samples.Count; k++)
            {
                var w = (samples[k].Pct - first.Pct) / span;
                samples[k] = (samples[k].Pct, samples[k].X - errX * w, samples[k].Y - errY * w);
            }

            _points = Resample(samples);
            RecordedNow = true;
        }

        /// <summary>
        /// Use an outline recorded elsewhere (SimHub's own map records): samples of lap distance
        /// and position in any order. Ignored when the samples do not cover the lap.
        /// </summary>
        /// <returns>True when the outline was taken.</returns>
        public bool LoadSamples(IEnumerable<(double Pct, double X, double Y)> samples)
        {
            var sorted = samples
                .Where(s => s.Pct >= 0 && s.Pct <= 1 && !double.IsNaN(s.X) && !double.IsNaN(s.Y))
                .OrderBy(s => s.Pct)
                .ToList();
            if (sorted.Count < 50) return false;

            // Close the loop with the first sample one lap later, then check for holes.
            sorted.Add((sorted[0].Pct + 1, sorted[0].X, sorted[0].Y));
            for (var k = 1; k < sorted.Count; k++)
            {
                // SimHub records have holes of up to ~5% (seen on Imola and Watkins Glen); bridge them.
                if (sorted[k].Pct - sorted[k - 1].Pct > 0.05) return false;
            }

            _points = Resample(sorted);
            RecordedNow = false;
            return true;
        }

        /// <summary>Even steps of lap distance from samples sorted by pct that span one lap.</summary>
        private static MapPoint[] Resample(List<(double Pct, double X, double Y)> samples)
        {
            var first = samples[0];
            var points = new MapPoint[Resolution];
            for (var i = 0; i < Resolution; i++)
            {
                var target = (double)i / Resolution;
                if (target < first.Pct) target += 1; // before the first sample: use the end of the lap
                var s = 0;
                while (s < samples.Count - 2 && samples[s + 1].Pct < target) s++;
                var a = samples[s];
                var b = samples[s + 1];
                var t = b.Pct > a.Pct ? (target - a.Pct) / (b.Pct - a.Pct) : 0;
                t = Math.Min(Math.Max(t, 0), 1);
                points[i] = new MapPoint(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
            }

            return points;
        }
    }

    /// <summary>
    /// Builds a flat position from speed and heading, for sims that do not give
    /// world coordinates (iRacing). Drift is fixed later by <see cref="TrackMap"/>.
    /// </summary>
    public sealed class DeadReckoning
    {
        private double? _lastTime;

        public double X { get; private set; }
        public double Y { get; private set; }

        /// <param name="timeSec">A clock in seconds (sim time).</param>
        /// <param name="speedMs">Speed in metres per second.</param>
        /// <param name="yawRad">Heading in radians, counter-clockwise positive.</param>
        public void Step(double timeSec, double speedMs, double yawRad)
        {
            var last = _lastTime;
            _lastTime = timeSec;
            if (last == null) return;

            var dt = timeSec - last.Value;
            if (dt <= 0 || dt > 1) return; // paused, reset or a hiccup: do not move
            X += speedMs * Math.Cos(yawRad) * dt;
            Y += speedMs * Math.Sin(yawRad) * dt;
        }
    }
}
