using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BoxBox.Core.Model;

namespace BoxBox.Plugin
{
    /// <summary>
    /// Converts SimHub's normalised game data (StatusDataBase and its Opponents list)
    /// into a <see cref="SessionSnapshot"/>. The same code serves iRacing and LMU.
    ///
    /// Fields are read by name through reflection, so a field that a SimHub version
    /// renames or drops shows up as one log line and an empty value, not a crash.
    /// The names below follow SimHub's game data as documented by the community and
    /// still need checking against a real install.
    /// </summary>
    internal sealed class SimHubAdapter
    {
        private readonly HashSet<string> _reportedMissing = new HashSet<string>();
        private readonly Action<string> _log;

        public SimHubAdapter(Action<string> log)
        {
            _log = log;
        }

        public SessionSnapshot Convert(object newData)
        {
            var snapshot = new SessionSnapshot
            {
                SimName = Str(newData, "GameName"),
                TrackName = Str(newData, "TrackName"),
                SessionTimeSec = Seconds(Get(newData, "SessionTimeSpan")) ?? 0,
                SessionTimeLeftSec = Seconds(Get(newData, "SessionTimeLeft")),
                PlayerFuelLiters = Num(newData, "Fuel") ?? 0,
                PlayerCompletedLaps = (int)(Num(newData, "CompletedLaps") ?? 0),
                PlayerInPitLane = Bool(newData, "IsInPitLane"),
                SimTimeOfDaySec = null, // needs the raw sim data; added in a later step
            };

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

            snapshot.Cars = cars;
            return snapshot;
        }

        private CarSnapshot ConvertCar(object o, int index)
        {
            var number = Str(o, "CarNumber");
            var name = Str(o, "Name");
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
                Tyre = TyreType.Unknown, // needs the raw sim data; added in a later step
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

        private double? Num(object target, string name)
        {
            var value = Get(target, name);
            switch (value)
            {
                case null: return null;
                case double d: return double.IsNaN(d) ? (double?)null : d;
                case float f: return float.IsNaN(f) ? (double?)null : f;
                case int i: return i;
                case long l: return l;
                case short s: return s;
                case byte b: return b;
                case TimeSpan t: return t.TotalSeconds;
                case IConvertible c:
                    try { return c.ToDouble(System.Globalization.CultureInfo.InvariantCulture); }
                    catch (FormatException) { return null; }
                    catch (InvalidCastException) { return null; }
                default: return null;
            }
        }

        private bool Bool(object target, string name)
        {
            var value = Get(target, name);
            switch (value)
            {
                case bool b: return b;
                case int i: return i != 0;
                case null: return false;
                default: return Num(target, name) is double d && d != 0;
            }
        }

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
