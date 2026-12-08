using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace BoxBox.Plugin
{
    /// <summary>
    /// Remembers the measured pit loss per sim and track in PluginsData\BoxBox\PitLoss.txt.
    /// The last three measurements are kept and their median is used, so one odd stop
    /// (a long refuel, a penalty) does not throw the prediction off.
    ///
    /// File format, one track per line: key, a tab, then up to three values in seconds
    /// separated by ";". It is plain text so it can be edited or deleted by hand.
    /// </summary>
    internal sealed class PitLossStore
    {
        private const int Keep = 3;

        private readonly string _path;
        private readonly Action<string> _log;
        private Dictionary<string, List<double>>? _data;

        public PitLossStore(Action<string> log)
        {
            _log = log;
            _path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PluginsData", "BoxBox", "PitLoss.txt");
        }

        /// <summary>Remembered pit loss for the track (median of the kept values), or null.</summary>
        public double? Get(string sessionKey)
        {
            var data = Load();
            return data.TryGetValue(sessionKey, out var values) && values.Count > 0 ? Median(values) : (double?)null;
        }

        /// <summary>Add a measurement for the track and save the file.</summary>
        public void Add(string sessionKey, double lossSec)
        {
            var data = Load();
            if (!data.TryGetValue(sessionKey, out var values))
            {
                values = new List<double>();
                data[sessionKey] = values;
            }

            values.Add(lossSec);
            while (values.Count > Keep) values.RemoveAt(0);

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                File.WriteAllLines(_path, data.Select(kv =>
                    kv.Key + "\t" + string.Join(";", kv.Value.Select(v => v.ToString("0.0##", CultureInfo.InvariantCulture)))));
                _log(string.Format(CultureInfo.InvariantCulture,
                    "BoxBox: pit loss {0:0.0}s saved for {1} (using {2:0.0}s)", lossSec, sessionKey, Median(values)));
            }
            catch (Exception ex)
            {
                _log("BoxBox: could not save pit loss " + _path + ": " + ex.Message);
            }
        }

        private Dictionary<string, List<double>> Load()
        {
            if (_data != null) return _data;
            _data = new Dictionary<string, List<double>>();
            try
            {
                if (!File.Exists(_path)) return _data;
                foreach (var line in File.ReadAllLines(_path))
                {
                    var tab = line.LastIndexOf('\t');
                    if (tab <= 0) continue;
                    var values = line.Substring(tab + 1)
                        .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(v => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN)
                        .Where(d => d > 0 && d < 600)
                        .ToList();
                    if (values.Count > 0) _data[line.Substring(0, tab)] = values;
                }
            }
            catch (Exception ex)
            {
                _log("BoxBox: could not read pit loss " + _path + ": " + ex.Message);
            }

            return _data;
        }

        private static double Median(List<double> values)
        {
            var sorted = values.OrderBy(v => v).ToList();
            var mid = sorted.Count / 2;
            return sorted.Count % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
        }
    }
}
