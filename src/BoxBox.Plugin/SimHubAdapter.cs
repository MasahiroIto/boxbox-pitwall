using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BoxBox.Core.Map;
using BoxBox.Core.Model;

namespace BoxBox.Plugin
{
    /// <summary>
    /// Converts SimHub's normalised game data (StatusDataBase and its Opponents list)
    /// into a <see cref="SessionSnapshot"/>. The same code serves iRacing and LMU;
    /// iRacing-only values (incidents, sim clock) come from SimHub's raw telemetry properties.
    ///
    /// Fields are read by name through reflection, so a field that a SimHub version
    /// renames or drops shows up as one log line and an empty value, not a crash.
    /// The names below were checked against GameReaderCommon.dll of an installed SimHub.
    /// </summary>
    internal sealed class SimHubAdapter
    {
        private const string IRacingTelemetry = "DataCorePlugin.GameRawData.Telemetry.";

        private readonly HashSet<string> _reportedMissing = new HashSet<string>();
        private readonly Action<string> _log;
        private readonly Func<string, object?> _property;
        private readonly DeadReckoning _reckoning = new DeadReckoning();
        private readonly IRacingTyres _iRacingTyres;
        private bool _isIRacing;

        /// <param name="log">Writes one line to the SimHub log.</param>
        /// <param name="property">Reads a SimHub property by its full name, null when missing.</param>
        public SimHubAdapter(Action<string> log, Func<string, object?> property)
        {
            _log = log;
            _property = property;
            _iRacingTyres = new IRacingTyres(log);
        }

        /// <param name="gameData">SimHub's GameData (holds GameName).</param>
        /// <param name="newData">GameData.NewData, a StatusDataBase.</param>
        public SessionSnapshot Convert(object gameData, object newData)
        {
            // iRacing gives a sim clock in its raw telemetry; other sims use SimHub's running game time.
            var iRacingTime = ToDouble(_property(IRacingTelemetry + "SessionTime"));
            var isIRacing = iRacingTime != null;
            _isIRacing = isIRacing;
            if (isIRacing) _iRacingTyres.Refresh();

            var trackId = Str(newData, "TrackIdWithConfig");
            var totalLaps = (int)(Num(newData, "TotalLaps") ?? 0);
            var maxFuel = Num(newData, "MaxFuel");

            var snapshot = new SessionSnapshot
            {
                SimName = Str(gameData, "GameName"),
                TrackName = Str(newData, "TrackName"),
                TrackId = string.IsNullOrEmpty(trackId) ? Str(newData, "TrackId") : trackId,
                SessionTimeSec = iRacingTime ?? Seconds(Get(newData, "GuessedElaspedGameTime")) ?? 0,
                SessionTimeLeftSec = Seconds(Get(newData, "SessionTimeLeft")),
                // iRacing reports "unlimited" laps as a huge number in timed races.
                TotalLaps = totalLaps > 0 && totalLaps < 5000 ? totalLaps : (int?)null,
                TankCapacityLiters = maxFuel > 0 ? maxFuel : null,
                PlayerFuelLiters = Num(newData, "Fuel") ?? 0,
                PlayerCompletedLaps = (int)(Num(newData, "CompletedLaps") ?? 0),
                PlayerInPitLane = Bool(newData, "IsInPitLane"),
                Flag = ReadFlag(newData),
                SimTimeOfDaySec = isIRacing ? ToDouble(_property(IRacingTelemetry + "SessionTimeOfDay")) : null,
                PlayerIncidents = isIRacing ? ToInt(_property(IRacingTelemetry + "PlayerCarMyIncidentCount")) : null,
                TeamIncidents = isIRacing ? ToInt(_property(IRacingTelemetry + "PlayerCarTeamIncidentCount")) : null,
            };

            ReadMapPosition(newData, snapshot, iRacingTime);

            var cars = new List<CarSnapshot>();
            if (Get(newData, "Opponents") is IEnumerable opponents)
            {
                var index = 0;
                foreach (var o in opponents)
                {
                    if (o == null) continue;
                    cars.Add(ConvertCar(o, index++));
                }
            }

            // The player's own compound is also in the main data; use it if the opponent entry has none.
            var me = cars.Find(c => c.IsPlayer);
            if (me != null && string.IsNullOrEmpty(me.TyreCompound) && !isIRacing)
            {
                me.TyreCompound = Str(newData, "FrontTyreCompound");
                me.Tyre = Core.Model.CarInfo.TyreTypeOf(me.TyreCompound);
            }

            snapshot.Cars = cars;
            return snapshot;
        }

        /// <summary>Log each new compound name once, so the names a sim uses can be checked.</summary>
        private void NoteCompound(string compound, string car)
        {
            if (string.IsNullOrEmpty(compound) || _seenCompounds.Count >= 30) return;
            if (_seenCompounds.Add(compound)) _log("BoxBox: tyre compound seen: \"" + compound + "\" (" + car + ")");
        }

        private readonly HashSet<string> _seenCompounds = new HashSet<string>();

        /// <summary>
        /// iRacing has no world position, so the map position is built from speed and heading.
        /// Other sims (LMU) give world coordinates; the ground plane is X and Z.
        /// </summary>
        private void ReadMapPosition(object newData, SessionSnapshot snapshot, double? iRacingTime)
        {
            if (iRacingTime != null)
            {
                var speed = ToDouble(_property(IRacingTelemetry + "Speed"));
                var yaw = ToDouble(_property(IRacingTelemetry + "Yaw"));
                if (speed == null || yaw == null) return;
                _reckoning.Step(iRacingTime.Value, speed.Value, yaw.Value);
                snapshot.PlayerMapX = _reckoning.X;
                snapshot.PlayerMapY = _reckoning.Y;
                return;
            }

            // Same axes as SimHub's map records (see TrackMapStore), so saved and live maps agree.
            if (Get(newData, "CarCoordinates") is double[] c && c.Length >= 3 && (c[0] != 0 || c[2] != 0))
            {
                snapshot.PlayerMapX = c[0];
                snapshot.PlayerMapY = -c[2];
            }
        }

        /// <summary>The most important flag that is out, from SimHub's Flag_* values.</summary>
        private FlagState ReadFlag(object d)
        {
            if (Bool(d, "Flag_Checkered")) return FlagState.Checkered;
            if (Bool(d, "Flag_Red")) return FlagState.Red;
            if (Bool(d, "Flag_Black")) return FlagState.Black;
            if (Bool(d, "Flag_FullCourseCaution")) return FlagState.FullCourseYellow;
            if (Bool(d, "Flag_Yellow")) return FlagState.Yellow;
            if (Bool(d, "Flag_Debris")) return FlagState.Debris;
            if (Bool(d, "Flag_Blue")) return FlagState.Blue;
            if (Bool(d, "Flag_White")) return FlagState.White;
            if (Bool(d, "Flag_Green")) return FlagState.Green;
            return FlagState.None;
        }

        private CarSnapshot ConvertCar(object o, int index)
        {
            var number = Str(o, "CarNumber");
            var name = Str(o, "Name");
            var carName = Str(o, "CarName");
            // In iRacing SimHub's letters do not say dry or wet (see IRacingTyres), so only trust iRacing's own names.
            var compound = _isIRacing ? _iRacingTyres.CompoundOf(number) ?? "" : Str(o, "FrontTyreCompound");
            NoteCompound(compound, carName);
            return new CarSnapshot
            {
                // Car number plus driver name keeps the id stable when the list is re-sorted.
                CarId = string.IsNullOrEmpty(number) ? name + "#" + index : number,
                Number = number,
                TeamName = Str(o, "TeamName"),
                DriverName = name,
                ClassName = Str(o, "CarClass"),
                Position = (int)(Num(o, "Position") ?? 0),
                ClassPosition = (int)(Num(o, "PositionInClass") ?? 0),
                CompletedLaps = (int)(Num(o, "CurrentLap") ?? 1) - 1,
                GapToClassLeaderSec = Num(o, "GaptoClassLeader"),
                LastLapSec = Seconds(Get(o, "LastLapTime")),
                BestLapSec = Seconds(Get(o, "BestLapTime")),
                LapDistPct = Num(o, "TrackPositionPercent"),
                InPitLane = Bool(o, "IsCarInPitLane") || Bool(o, "IsCarInPit"),
                IsPlayer = Bool(o, "IsPlayer"),
                TyreCompound = compound,
                Tyre = Core.Model.CarInfo.TyreTypeOf(compound),
                CarName = carName,
                ClassColor = Str(o, "CarClassColor"),
            };
        }

        private object? Get(object target, string name)
        {
            var type = target.GetType();
            var prop = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (prop != null) return prop.GetValue(target);
            var field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (field != null) return field.GetValue(target);

            var key = type.Name + "." + name;
            if (_reportedMissing.Add(key)) _log("BoxBox: SimHub field not found: " + key);
            return null;
        }

        private string Str(object target, string name) => Get(target, name)?.ToString() ?? "";

        private double? Num(object target, string name) => ToDouble(Get(target, name));

        private static double? ToDouble(object? value)
        {
            switch (value)
            {
                case null: return null;
                case double d: return double.IsNaN(d) ? (double?)null : d;
                case float f: return float.IsNaN(f) ? (double?)null : f;
                case int i: return i;
                case long l: return l;
                case short s: return s;
                case byte b: return b;
                case bool b: return b ? 1 : 0;
                case TimeSpan t: return t.TotalSeconds;
                case IConvertible c:
                    try { return c.ToDouble(System.Globalization.CultureInfo.InvariantCulture); }
                    catch (FormatException) { return null; }
                    catch (InvalidCastException) { return null; }
                default: return null;
            }
        }

        private static int? ToInt(object? value) => ToDouble(value) is double d ? (int)d : (int?)null;

        private bool Bool(object target, string name) => ToDouble(Get(target, name)) is double d && d != 0;

        private static double? Seconds(object? value)
        {
            switch (value)
            {
                case TimeSpan t when t > TimeSpan.Zero: return t.TotalSeconds;
                case double d when d > 0: return d;
                default: return null;
            }
        }
    }
}
