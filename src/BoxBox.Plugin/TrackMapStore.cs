using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BoxBox.Core.Map;

namespace BoxBox.Plugin
{
    /// <summary>
    /// Saves learned track outlines next to SimHub (PluginsData\BoxBox\TrackMaps), one text file
    /// per sim and track, so the map shows from the first lap next time.
    /// </summary>
    internal sealed class TrackMapStore
    {
        private readonly string _folder;
        private readonly Action<string> _log;

        public TrackMapStore(Action<string> log)
        {
            _log = log;
            _folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PluginsData", "BoxBox", "TrackMaps");
        }

        public IReadOnlyList<MapPoint>? Load(string sessionKey)
        {
            var path = PathFor(sessionKey);
            try
            {
                if (!File.Exists(path)) return null;
                var points = new List<MapPoint>();
                foreach (var line in File.ReadAllLines(path))
                {
                    var parts = line.Split(',');
                    if (parts.Length != 2) continue;
                    points.Add(new MapPoint(
                        double.Parse(parts[0], CultureInfo.InvariantCulture),
                        double.Parse(parts[1], CultureInfo.InvariantCulture)));
                }

                return points.Count == TrackMap.Resolution ? points : null;
            }
            catch (Exception ex)
            {
                _log("BoxBox: could not read track map " + path + ": " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// SimHub records a lap of every track it sees in PluginsData\{game}\MapRecords\{track}.shtl
        /// (gzip JSON with CarCoordinates [x, y, z] and lap distance "p"). Use it when BoxBox has
        /// no map of its own, so the map shows without driving a lap first.
        /// The ground plane is X and -Z, which matches BoxBox's own iRacing maps.
        /// </summary>
        /// <param name="gameName">SimHub game code, for example "IRacing" or "LMU".</param>
        /// <param name="trackNames">File names to try, most specific first.</param>
        public bool LoadFromSimHub(TrackMap map, string gameName, IEnumerable<string> trackNames)
        {
            if (string.IsNullOrEmpty(gameName)) return false;
            var folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PluginsData", gameName, "MapRecords");
            if (!Directory.Exists(folder)) return false;

            foreach (var name in trackNames.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct())
            {
                var path = Path.Combine(folder, name + ".shtl");
                if (!File.Exists(path)) continue;
                try
                {
                    string json;
                    using (var file = File.OpenRead(path))
                    using (var gz = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Decompress))
                    using (var reader = new StreamReader(gz))
                    {
                        json = reader.ReadToEnd();
                    }

                    var samples = SampleRegex.Matches(json).Cast<System.Text.RegularExpressions.Match>().Select(m => (
                        Pct: double.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture),
                        X: double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                        Y: -double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture)));
                    if (map.LoadSamples(samples))
                    {
                        _log("BoxBox: using SimHub track map " + path);
                        return true;
                    }

                    _log("BoxBox: SimHub track map not usable (gaps): " + path);
                }
                catch (Exception ex)
                {
                    _log("BoxBox: could not read SimHub track map " + path + ": " + ex.Message);
                }
            }

            return false;
        }

        // {"Key":"…","Value":[x,y,z],"CurrentSector":1,"p":0.0004}
        private static readonly System.Text.RegularExpressions.Regex SampleRegex = new System.Text.RegularExpressions.Regex(
            "\"Value\":\\[([-0-9.Ee+]+),([-0-9.Ee+]+),([-0-9.Ee+]+)\\][^}]*?\"p\":([-0-9.Ee+]+)",
            System.Text.RegularExpressions.RegexOptions.Compiled);

        public void Save(string sessionKey, IReadOnlyList<MapPoint> points)
        {
            var path = PathFor(sessionKey);
            try
            {
                Directory.CreateDirectory(_folder);
                File.WriteAllLines(path, points.Select(p =>
                    p.X.ToString("R", CultureInfo.InvariantCulture) + "," + p.Y.ToString("R", CultureInfo.InvariantCulture)));
                _log("BoxBox: saved track map " + path);
            }
            catch (Exception ex)
            {
                _log("BoxBox: could not save track map " + path + ": " + ex.Message);
            }
        }

        private string PathFor(string sessionKey)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var name = new string(sessionKey.Select(ch => invalid.Contains(ch) || ch == ' ' ? '_' : ch).ToArray());
            return Path.Combine(_folder, name + ".txt");
        }
    }
}
