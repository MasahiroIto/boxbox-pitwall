using System;
using System.Globalization;

namespace BoxBox.Core
{
    /// <summary>Text formats used on the pitwall screen.</summary>
    public static class Formatting
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>138.412 -> "2:18.412". Null or non-positive -> "—".</summary>
        public static string LapTime(double? seconds)
        {
            if (seconds == null || seconds <= 0 || double.IsNaN(seconds.Value)) return "—";
            var totalMs = (long)Math.Round(seconds.Value * 1000);
            var minutes = totalMs / 60000;
            var rest = (totalMs % 60000) / 1000.0;
            return minutes > 0
                ? string.Format(Inv, "{0}:{1:00.000}", minutes, rest)
                : rest.ToString("0.000", Inv);
        }

        /// <summary>A gap in seconds: 12.34 -> "+12.3".</summary>
        public static string Gap(double seconds) => "+" + Math.Abs(seconds).ToString("0.0", Inv);

        /// <summary>1 -> "+1 Lap", 2 -> "+2 Laps".</summary>
        public static string LapsDown(int laps) => laps == 1 ? "+1 Lap" : "+" + laps.ToString(Inv) + " Laps";

        /// <summary>Clock text: 6138 -> "1:42:18". Null -> "—".</summary>
        public static string Clock(double? seconds)
        {
            if (seconds == null || double.IsNaN(seconds.Value)) return "—";
            var t = TimeSpan.FromSeconds(Math.Max(0, Math.Floor(seconds.Value)));
            return string.Format(Inv, "{0}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds);
        }

        /// <summary>Time of day: 51780 -> "14:23". Wraps past midnight. Null -> "—".</summary>
        public static string TimeOfDay(double? secondsSinceMidnight)
        {
            if (secondsSinceMidnight == null || double.IsNaN(secondsSinceMidnight.Value)) return "—";
            var s = ((long)Math.Floor(secondsSinceMidnight.Value) % 86400 + 86400) % 86400;
            return string.Format(Inv, "{0:00}:{1:00}", s / 3600, (s % 3600) / 60);
        }

        /// <summary>Litres with one decimal: 23.14 -> "23.1 L". Null -> "—".</summary>
        public static string Liters(double? liters, bool signed = false)
        {
            if (liters == null || double.IsNaN(liters.Value)) return "—";
            var text = liters.Value.ToString("0.0", Inv) + " L";
            return signed && liters.Value > 0 ? "+" + text : text;
        }
    }
}
