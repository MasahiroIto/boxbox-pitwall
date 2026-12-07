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

        /// <summary>Compound name as the sim gives it ("Hard", "Wet", "Soft"...), empty when unknown.</summary>
        public string TyreCompound { get; set; } = "";

        /// <summary>Class colour from the sim ("#FFDA59", "0xffda59"...), empty when unknown.</summary>
        public string ClassColor { get; set; } = "";

        /// <summary>Car model name, for example "Ferrari 296 GT3".</summary>
        public string CarName { get; set; } = "";
    }

    /// <summary>The flag shown to the player, most important one only.</summary>
    public enum FlagState
    {
        None,
        Green,
        Blue,
        White,
        Yellow,
        Debris,
        FullCourseYellow,
        Black,
        Red,
        Checkered,
    }

    /// <summary>Everything the pitwall needs from one sim update.</summary>
    public sealed class SessionSnapshot
    {
        public string SimName { get; set; } = "";
        public string TrackName { get; set; } = "";

        /// <summary>Track id including the layout, used as the key of the saved track map.</summary>
        public string TrackId { get; set; } = "";

        /// <summary>Total race laps for a lap-limited session, otherwise null.</summary>
        public int? TotalLaps { get; set; }

        /// <summary>Fuel tank size in litres, when the sim gives it.</summary>
        public double? TankCapacityLiters { get; set; }

        public FlagState Flag { get; set; }

        /// <summary>Incident points of the player (iRacing only).</summary>
        public int? PlayerIncidents { get; set; }

        /// <summary>Incident points of the player's team (iRacing team races).</summary>
        public int? TeamIncidents { get; set; }

        /// <summary>Player position in a flat 2D frame for drawing the track map; null when unknown.</summary>
        public double? PlayerMapX { get; set; }
        public double? PlayerMapY { get; set; }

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
