using System.Collections.Generic;
using System.Linq;
using BoxBox.Core.Fuel;
using BoxBox.Core.Model;
using BoxBox.Core.Timing;

namespace BoxBox.Core
{
    /// <summary>What the pitwall screen shows after one update. Never changed once built.</summary>
    public sealed class PitwallState
    {
        public static readonly PitwallState Empty = new PitwallState();

        public string SimName { get; internal set; } = "";
        public string TrackName { get; internal set; } = "";
        public double? SessionTimeLeftSec { get; internal set; }
        public double? SimTimeOfDaySec { get; internal set; }
        public int PlayerLap { get; internal set; }

        public double FuelLiters { get; internal set; }
        public double? FuelPerLap { get; internal set; }
        public double? FuelLapsRemaining { get; internal set; }
        public double? LapsToGo { get; internal set; }
        public double? FuelToFinish { get; internal set; }
        public double? FuelToAddToFinish { get; internal set; }

        public IReadOnlyList<TimingRow> Rows { get; internal set; } = new List<TimingRow>();
    }

    /// <summary>
    /// Sim-independent heart of the plugin: takes one <see cref="SessionSnapshot"/> per update
    /// and keeps fuel, timing and pit history between updates.
    /// </summary>
    public sealed class PitwallEngine
    {
        private readonly FuelCalculator _fuel;
        private readonly TimingBoard _timing = new TimingBoard();
        private string _sessionKey = "";

        public PitwallEngine(int fuelWindowLaps = 5)
        {
            _fuel = new FuelCalculator(fuelWindowLaps);
        }

        public PitwallState Update(SessionSnapshot s)
        {
            // A new track or sim means a new session: forget the old history.
            var key = s.SimName + "|" + s.TrackName;
            if (key != _sessionKey)
            {
                _sessionKey = key;
                _fuel.Reset();
                _timing.Reset();
            }

            _fuel.Update(s.PlayerCompletedLaps, s.PlayerFuelLiters, s.PlayerInPitLane);
            var rows = _timing.Update(s);

            var player = s.Cars.FirstOrDefault(c => c.IsPlayer);
            var lapTime = player?.LastLapSec ?? player?.BestLapSec;
            var lapsToGo = FuelCalculator.EstimateLapsToGo(s.SessionTimeLeftSec, lapTime, player?.LapDistPct ?? 0);

            return new PitwallState
            {
                SimName = s.SimName,
                TrackName = s.TrackName,
                SessionTimeLeftSec = s.SessionTimeLeftSec,
                SimTimeOfDaySec = s.SimTimeOfDaySec,
                PlayerLap = s.PlayerCompletedLaps + 1,
                FuelLiters = s.PlayerFuelLiters,
                FuelPerLap = _fuel.AveragePerLap,
                FuelLapsRemaining = _fuel.LapsRemaining(),
                LapsToGo = lapsToGo,
                FuelToFinish = lapsToGo == null ? null : _fuel.FuelForLaps(lapsToGo.Value),
                FuelToAddToFinish = lapsToGo == null ? null : _fuel.FuelToAddForLaps(lapsToGo.Value),
                Rows = rows,
            };
        }
    }
}
