using System;
using System.Collections.Generic;
using System.Linq;
using BoxBox.Core.Fuel;
using BoxBox.Core.Map;
using BoxBox.Core.Model;
using BoxBox.Core.Timing;

namespace BoxBox.Core
{
    /// <summary>One car drawn on the track map.</summary>
    public sealed class MapCar
    {
        public string Number { get; internal set; } = "";
        public double X { get; internal set; }
        public double Y { get; internal set; }
        public bool IsPlayer { get; internal set; }
        public bool SameClass { get; internal set; }
        public bool InPitLane { get; internal set; }

        /// <summary>Class colour as the sim gives it, empty when unknown.</summary>
        public string ClassColor { get; internal set; } = "";
    }

    /// <summary>What the pitwall screen shows after one update. Never changed once built.</summary>
    public sealed class PitwallState
    {
        public static readonly PitwallState Empty = new PitwallState();

        public string SimName { get; internal set; } = "";
        public string TrackName { get; internal set; } = "";
        public double? SessionTimeLeftSec { get; internal set; }
        public double? SimTimeOfDaySec { get; internal set; }
        public int PlayerLap { get; internal set; }
        public int? TotalLaps { get; internal set; }

        public FlagState Flag { get; internal set; }
        public int? PlayerIncidents { get; internal set; }
        public int? TeamIncidents { get; internal set; }

        public double FuelLiters { get; internal set; }
        public double? FuelPerLap { get; internal set; }
        public double? FuelLapsRemaining { get; internal set; }
        public double? LapsToGo { get; internal set; }
        public double? TankCapacity { get; internal set; }

        /// <summary>Litres needed from now to the flag.</summary>
        public double? FuelToFinish { get; internal set; }

        /// <summary>Litres to add over all remaining stops.</summary>
        public double? FuelToAddToFinish { get; internal set; }

        /// <summary>Litres to add if pitting now, capped at what fits in the tank.</summary>
        public double? FuelAddNow { get; internal set; }

        public int? StopsToFinish { get; internal set; }
        public double? FullTankLaps { get; internal set; }

        /// <summary>Player lap numbers between which a stop still reaches the flag with <see cref="StopsToFinish"/> stops.</summary>
        public int? PitWindowOpenLap { get; internal set; }
        public int? PitWindowCloseLap { get; internal set; }

        public IReadOnlyList<TimingRow> Rows { get; internal set; } = new List<TimingRow>();

        public IReadOnlyList<MapPoint> TrackOutline { get; internal set; } = new List<MapPoint>();
        public IReadOnlyList<MapCar> MapCars { get; internal set; } = new List<MapCar>();

        /// <summary>Where the player would rejoin after a stop now; null until a lap time is known.</summary>
        public PitExitPrediction? PitExit { get; internal set; }

        /// <summary>Map position of the pit exit prediction.</summary>
        public MapCar? PitExitMarker { get; internal set; }

        /// <summary>Progress (0..1) of the lap that is being recorded for the map, while no map is ready.</summary>
        public double MapRecordingProgress { get; internal set; }
    }

    /// <summary>
    /// Sim-independent heart of the plugin: takes one <see cref="SessionSnapshot"/> per update
    /// and keeps fuel, timing, map and pit history between updates.
    /// </summary>
    public sealed class PitwallEngine
    {
        private readonly FuelCalculator _fuel;
        private readonly LapTimeTracker _lapTimes = new LapTimeTracker();
        private readonly PitLossLearner _pitLoss = new PitLossLearner();
        private readonly TimingBoard _timing = new TimingBoard();
        private string _sessionKey = "";

        public PitwallEngine(int fuelWindowLaps = 5)
        {
            _fuel = new FuelCalculator(fuelWindowLaps);
        }

        /// <summary>Track outline for the current track. The plugin loads and saves it.</summary>
        public TrackMap Map { get; } = new TrackMap();

        /// <summary>Pit loss in seconds used until the player has stopped once in this session.</summary>
        public double DefaultPitLossSec { get; set; } = 60;

        /// <summary>
        /// Pit loss remembered for the current track from earlier sessions, or null.
        /// The plugin sets it when the track changes; it beats the default but not a stop measured now.
        /// </summary>
        public double? TrackPitLossSec { get; set; }

        /// <summary>The pit loss measured from the player's last stop in this session, or null.</summary>
        public double? MeasuredPitLossSec => _pitLoss.LossSec;

        /// <summary>Stops measured in this session; changes whenever a new measurement arrives.</summary>
        public int PitLossMeasurements => _pitLoss.Measurements;

        /// <summary>Key of the current session (sim and track); changes when the track changes.</summary>
        public string SessionKey => _sessionKey;

        public PitwallState Update(SessionSnapshot s)
        {
            // A new track or sim means a new session: forget the old history.
            var key = s.SimName + "|" + (string.IsNullOrEmpty(s.TrackId) ? s.TrackName : s.TrackId);
            if (key != _sessionKey)
            {
                _sessionKey = key;
                _fuel.Reset();
                _lapTimes.Reset();
                _pitLoss.Reset();
                TrackPitLossSec = null;
                _timing.Reset();
                Map.Reset();
            }

            _fuel.Update(s.PlayerCompletedLaps, s.PlayerFuelLiters, s.PlayerInPitLane);
            var rows = _timing.Update(s);

            var player = s.Cars.FirstOrDefault(c => c.IsPlayer);
            _pitLoss.Update(player?.LastLapSec, s.PlayerInPitLane, _lapTimes.Typical);
            _lapTimes.Update(player?.LastLapSec, s.PlayerInPitLane);

            if (player?.LapDistPct is double pct && s.PlayerMapX is double mx && s.PlayerMapY is double my)
            {
                Map.Feed(pct, mx, my, s.PlayerInPitLane);
            }

            var lapTime = _lapTimes.Typical ?? player?.LastLapSec ?? player?.BestLapSec;
            var (loss, source) = _pitLoss.LossSec is double measured ? (measured, PitLossSource.Measured)
                : TrackPitLossSec is double saved ? (saved, PitLossSource.Saved)
                : (DefaultPitLossSec, PitLossSource.Default);
            var pitExit = Timing.PitExit.Predict(s.Cars, loss, lapTime, source);
            var fraction = player?.LapDistPct ?? 0;
            var lapsToGo = EstimateLapsToGo(s, lapTime, fraction);
            var plan = StintPlan.Build(s.PlayerFuelLiters, _fuel.AveragePerLap, lapsToGo, s.TankCapacityLiters);
            var playerLap = s.PlayerCompletedLaps + 1;

            return new PitwallState
            {
                SimName = s.SimName,
                TrackName = s.TrackName,
                SessionTimeLeftSec = s.SessionTimeLeftSec,
                SimTimeOfDaySec = s.SimTimeOfDaySec,
                PlayerLap = playerLap,
                TotalLaps = s.TotalLaps,
                Flag = s.Flag,
                PlayerIncidents = s.PlayerIncidents,
                TeamIncidents = s.TeamIncidents,
                FuelLiters = s.PlayerFuelLiters,
                FuelPerLap = _fuel.AveragePerLap,
                FuelLapsRemaining = _fuel.LapsRemaining(),
                LapsToGo = lapsToGo,
                TankCapacity = s.TankCapacityLiters,
                FuelToFinish = plan?.FuelToFinish,
                FuelToAddToFinish = plan?.TotalToAdd,
                FuelAddNow = plan?.AddNow,
                StopsToFinish = plan?.Stops,
                FullTankLaps = plan?.FullTankLaps,
                // "Box at the end of lap N": the car is at lap position completed + fraction now.
                PitWindowOpenLap = plan?.WindowOpensInLaps is double open
                    ? (int)Math.Ceiling(s.PlayerCompletedLaps + fraction + open - 1e-9)
                    : (int?)null,
                PitWindowCloseLap = plan?.WindowOpensInLaps != null && plan.WindowClosesInLaps is double close
                    ? (int)Math.Floor(s.PlayerCompletedLaps + fraction + close)
                    : (int?)null,
                Rows = rows,
                TrackOutline = Map.Points,
                MapCars = BuildMapCars(s, player),
                MapRecordingProgress = Map.RecordingProgress,
                PitExit = pitExit,
                PitExitMarker = pitExit?.MapPct is double exitPct && Map.PointAt(exitPct) is MapPoint exitPoint
                    ? new MapCar { X = exitPoint.X, Y = exitPoint.Y, IsPlayer = true }
                    : null,
            };
        }

        /// <summary>
        /// Laps still to run. A lap-limited race counts laps; a timed race uses the typical lap time.
        /// When both limits are set, the one that ends first wins.
        /// </summary>
        private static double? EstimateLapsToGo(SessionSnapshot s, double? lapTime, double fraction)
        {
            double? byLaps = null;
            if (s.TotalLaps is int total && total > 0)
            {
                byLaps = Math.Max(0, total - s.PlayerCompletedLaps - Math.Min(Math.Max(fraction, 0), 1));
            }

            var byTime = FuelCalculator.EstimateLapsToGo(s.SessionTimeLeftSec, lapTime, fraction);
            if (byLaps == null) return byTime;
            if (byTime == null) return byLaps;
            return Math.Min(byLaps.Value, byTime.Value);
        }

        private List<MapCar> BuildMapCars(SessionSnapshot s, CarSnapshot? player)
        {
            var list = new List<MapCar>();
            if (!Map.IsReady) return list;

            foreach (var car in s.Cars)
            {
                if (car.LapDistPct is not double pct) continue;
                if (Map.PointAt(pct) is not MapPoint p) continue;
                list.Add(new MapCar
                {
                    Number = car.Number,
                    X = p.X,
                    Y = p.Y,
                    IsPlayer = car.IsPlayer,
                    SameClass = player != null && car.ClassName == player.ClassName,
                    InPitLane = car.InPitLane,
                    ClassColor = car.ClassColor,
                });
            }

            // Draw the player last so it is on top.
            return list.OrderBy(c => c.IsPlayer).ThenBy(c => c.SameClass).ToList();
        }
    }
}
