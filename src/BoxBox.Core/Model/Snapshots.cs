using System.Collections.Generic;

namespace BoxBox.Core.Model
{
    /// <summary>Tyre type as far as the pitwall cares: dry or wet.</summary>
    public enum TyreType
    {
        Unknown,
        Dry,
        Wet,
    }

    /// <summary>
    /// One car at one moment, already converted from whatever the sim provides.
    /// Times are in seconds; null means "the sim did not give a value".
    /// </summary>
    public sealed class CarSnapshot
    {
        public string CarId { get; set; } = "";
        public string Number { get; set; } = "";
        public string TeamName { get; set; } = "";
        public string DriverName { get; set; } = "";
        public string ClassName { get; set; } = "";

        /// <summary>Overall position, 1-based. 0 when unknown.</summary>
        public int Position { get; set; }

        /// <summary>Position inside the car's class, 1-based. 0 when unknown.</summary>
        public int ClassPosition { get; set; }

        /// <summary>Laps completed by this car.</summary>
        public int CompletedLaps { get; set; }

        /// <summary>Gap to the class leader in seconds, when on the same lap.</summary>
        public double? GapToClassLeaderSec { get; set; }

        public double? LastLapSec { get; set; }
        public double? BestLapSec { get; set; }

        /// <summary>Distance around the current lap, 0..1.</summary>
        public double? LapDistPct { get; set; }

        public bool InPitLane { get; set; }
        public bool IsPlayer { get; set; }
        public TyreType Tyre { get; set; }
    }

    /// <summary>Everything the pitwall needs from one sim update.</summary>
    public sealed class SessionSnapshot
    {
        public string SimName { get; set; } = "";
        public string TrackName { get; set; } = "";

        /// <summary>Session clock in seconds since the session started.</summary>
        public double SessionTimeSec { get; set; }

        /// <summary>Time left in the session, when the session is timed.</summary>
        public double? SessionTimeLeftSec { get; set; }

        /// <summary>Time of day inside the sim, seconds since midnight, when available.</summary>
        public double? SimTimeOfDaySec { get; set; }

        public double PlayerFuelLiters { get; set; }
        public int PlayerCompletedLaps { get; set; }
        public bool PlayerInPitLane { get; set; }

        public IReadOnlyList<CarSnapshot> Cars { get; set; } = new List<CarSnapshot>();
    }
}
