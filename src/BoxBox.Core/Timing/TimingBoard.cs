using System;
using System.Collections.Generic;
using System.Linq;
using BoxBox.Core.Model;
using BoxBox.Core.Pit;

namespace BoxBox.Core.Timing
{
    /// <summary>One line of the timing table, ready to show.</summary>
    public sealed class TimingRow
    {
        public string CarId { get; set; } = "";
        public int ClassPosition { get; set; }
        public string Number { get; set; } = "";
        public string TeamName { get; set; } = "";
        public TyreType Tyre { get; set; }

        /// <summary>Letter for the tyre badge (W, S, M, H...), empty when unknown.</summary>
        public string TyreLetter { get; set; } = "";

        /// <summary>Car manufacturer, for example "Ferrari".</summary>
        public string Make { get; set; } = "";

        /// <summary>Class colour as the sim gives it, empty when unknown.</summary>
        public string ClassColor { get; set; } = "";

        /// <summary>True when the last lap is the car's best lap (shown in green, like broadcast timing).</summary>
        public bool IsPersonalBestLast { get; set; }

        public string GapText { get; set; } = "";
        public string IntervalText { get; set; } = "";
        public double? IntervalSec { get; set; }
        public IntervalTrend IntervalTrend { get; set; }

        public string LastLapText { get; set; } = "";
        public string BestLapText { get; set; } = "";

        /// <summary>True for the fastest best lap in the class.</summary>
        public bool IsClassBest { get; set; }

        public bool IsPlayer { get; set; }
        public bool InPitLane { get; set; }

        /// <summary>Seconds since pit entry while in the pit lane.</summary>
        public double? PitElapsedSec { get; set; }

        public int PitStops { get; set; }
        public double? LastPitLaneSec { get; set; }

        /// <summary>"3 · 67.8": stops and last pit lane time.</summary>
        public string PitText { get; set; } = "";
    }

    /// <summary>
    /// Turns the cars of one update into the timing table for the player's class,
    /// and keeps the interval trend and pit lane history between updates.
    /// </summary>
    public sealed class TimingBoard
    {
        private readonly IntervalTrendTracker _trend = new IntervalTrendTracker();
        private readonly PitLaneTracker _pits = new PitLaneTracker();

        public IntervalTrendTracker Trend => _trend;
        public PitLaneTracker Pits => _pits;

        public void Reset()
        {
            _trend.Reset();
            _pits.Reset();
        }

        public IReadOnlyList<TimingRow> Update(SessionSnapshot session)
        {
            foreach (var car in session.Cars)
            {
                _pits.Update(car.CarId, car.InPitLane, session.SessionTimeSec);
            }

            var player = session.Cars.FirstOrDefault(c => c.IsPlayer);
            var className = player?.ClassName;

            var cars = session.Cars
                .Where(c => className == null || c.ClassName == className)
                .OrderBy(c => c.ClassPosition > 0 ? c.ClassPosition : int.MaxValue)
                .ThenBy(c => c.Position > 0 ? c.Position : int.MaxValue)
                .ToList();

            var classBest = cars
                .Where(c => c.BestLapSec > 0)
                .Select(c => c.BestLapSec!.Value)
                .DefaultIfEmpty(double.NaN)
                .Min();

            var leader = cars.FirstOrDefault();
            var rows = new List<TimingRow>(cars.Count);
            CarSnapshot? ahead = null;

            foreach (var car in cars)
            {
                var pit = _pits.Get(car.CarId);
                var row = new TimingRow
                {
                    CarId = car.CarId,
                    ClassPosition = car.ClassPosition,
                    Number = car.Number,
                    TeamName = string.IsNullOrEmpty(car.TeamName) ? car.DriverName : car.TeamName,
                    Tyre = car.Tyre != TyreType.Unknown ? car.Tyre : CarInfo.TyreTypeOf(car.TyreCompound),
                    TyreLetter = CarInfo.TyreLetter(car.TyreCompound),
                    Make = CarInfo.Make(car.CarName),
                    ClassColor = car.ClassColor,
                    IsPersonalBestLast = car.LastLapSec > 0 && car.BestLapSec > 0 && Math.Abs(car.LastLapSec!.Value - car.BestLapSec!.Value) < 0.0005,
                    LastLapText = Formatting.LapTime(car.LastLapSec),
                    BestLapText = Formatting.LapTime(car.BestLapSec),
                    IsClassBest = car.BestLapSec > 0 && !double.IsNaN(classBest) && Math.Abs(car.BestLapSec!.Value - classBest) < 0.0005,
                    IsPlayer = car.IsPlayer,
                    InPitLane = car.InPitLane,
                    PitElapsedSec = pit.ElapsedSec(session.SessionTimeSec),
                    PitStops = pit.Stops,
                    LastPitLaneSec = pit.LastPitLaneSec,
                    PitText = pit.LastPitLaneSec == null
                        ? pit.Stops.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        : pit.Stops + " · " + pit.LastPitLaneSec.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
                };

                if (leader == null || ReferenceEquals(car, leader))
                {
                    row.GapText = "Leader";
                }
                else
                {
                    row.GapText = GapText(car, leader);
                    var interval = IntervalSec(car, ahead!);
                    row.IntervalSec = interval;
                    row.IntervalText = interval != null
                        ? Math.Abs(interval.Value).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                        : LapsText(ahead!.CompletedLaps - car.CompletedLaps);
                    _trend.Record(car.CarId, car.CompletedLaps, interval);
                    row.IntervalTrend = _trend.Trend(car.CarId);
                }

                rows.Add(row);
                ahead = car;
            }

            return rows;
        }

        private static string GapText(CarSnapshot car, CarSnapshot leader)
        {
            var lapsDown = LapsBehind(car, leader);
            if (lapsDown > 0) return Formatting.LapsDown(lapsDown);
            return car.GapToClassLeaderSec != null ? Formatting.Gap(car.GapToClassLeaderSec.Value) : "—";
        }

        /// <summary>Seconds to the car ahead, or null when a lap or more apart or unknown.</summary>
        private static double? IntervalSec(CarSnapshot car, CarSnapshot ahead)
        {
            if (LapsBehind(car, ahead) > 0) return null;
            var mine = car.GapToClassLeaderSec;
            var theirs = ahead.ClassPosition <= 1 && ahead.GapToClassLeaderSec == null ? 0 : ahead.GapToClassLeaderSec;
            if (mine == null || theirs == null) return null;
            return mine.Value - theirs.Value;
        }

        /// <summary>
        /// Whole laps behind, using completed laps and lap distance so a car that has
        /// just crossed the line is not counted as a lap ahead.
        /// </summary>
        private static int LapsBehind(CarSnapshot car, CarSnapshot other)
        {
            var mine = car.CompletedLaps + (car.LapDistPct ?? 0);
            var theirs = other.CompletedLaps + (other.LapDistPct ?? 0);
            var diff = theirs - mine;
            return diff >= 1 ? (int)Math.Floor(diff) : 0;
        }

        private static string LapsText(int laps) => laps == 1 ? "1 Lap" : Math.Max(laps, 1) + " Laps";
    }
}
