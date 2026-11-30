using System;
using System.Collections.Generic;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Text.RegularExpressions;

namespace BoxBox.Plugin
{
    /// <summary>
    /// Tyre compound of every car in iRacing, read straight from iRacing's shared memory.
    ///
    /// SimHub turns iRacing's compound index into letters ("S" for index 0, "M" for 1) without
    /// knowing what the index means, so a wet tyre shows up as "M". iRacing's session info
    /// lists what each index is (DriverTires: 0 = "Hard", 1 = "Wet" on a GT3), and the
    /// telemetry variable CarIdxTireCompound gives the index per car.
    /// </summary>
    internal sealed class IRacingTyres : IDisposable
    {
        private const string MapName = "Local\\IRSDKMemMapFileName";
        private const int VarHeaderSize = 144;

        private readonly Action<string> _log;
        private MemoryMappedFile? _file;
        private MemoryMappedViewAccessor? _view;
        private int _sessionInfoUpdate = -1;
        private int _compoundOffset = -1;
        private int _compoundCount;
        private DateTime _nextOpenTry = DateTime.MinValue;

        /// <summary>Compound index to name, from DriverTires.</summary>
        private readonly Dictionary<int, string> _compounds = new Dictionary<int, string>();

        /// <summary>Car number to CarIdx, from the Drivers list.</summary>
        private readonly Dictionary<string, int> _carIdx = new Dictionary<string, int>();

        private int[] _current = Array.Empty<int>();

        public IRacingTyres(Action<string> log)
        {
            _log = log;
        }

        /// <summary>Read the latest compound of every car. Call once per update.</summary>
        public void Refresh()
        {
            try
            {
                if (!Open()) return;
                var view = _view!;

                var update = view.ReadInt32(12);
                if (update != _sessionInfoUpdate)
                {
                    _sessionInfoUpdate = update;
                    ReadSessionInfo(view);
                    FindCompoundVariable(view);
                }

                if (_compoundOffset < 0) return;

                // iRacing keeps several telemetry buffers; the one with the highest tick is the newest.
                var numBuf = view.ReadInt32(32);
                int bestTick = int.MinValue, bestOffset = -1;
                for (var i = 0; i < numBuf && i < 4; i++)
                {
                    var tick = view.ReadInt32(48 + i * 16);
                    if (tick > bestTick)
                    {
                        bestTick = tick;
                        bestOffset = view.ReadInt32(48 + i * 16 + 4);
                    }
                }

                if (bestOffset < 0) return;
                var values = new int[_compoundCount];
                view.ReadArray(bestOffset + _compoundOffset, values, 0, _compoundCount);
                _current = values;
            }
            catch (Exception ex)
            {
                _log("BoxBox: could not read iRacing tyres: " + ex.Message);
                Close();
            }
        }

        /// <summary>Compound name ("Hard", "Wet"...) of the car with this number, or null when unknown.</summary>
        public string? CompoundOf(string carNumber)
        {
            if (!_carIdx.TryGetValue(carNumber, out var idx)) return null;
            if (idx < 0 || idx >= _current.Length) return null;
            var compound = _current[idx];
            if (compound < 0) return null; // not on track or not known yet
            return _compounds.TryGetValue(compound, out var name) ? name : null;
        }

        private bool Open()
        {
            if (_view != null) return true;
            if (DateTime.UtcNow < _nextOpenTry) return false;
            _nextOpenTry = DateTime.UtcNow.AddSeconds(5);
            try
            {
                _file = MemoryMappedFile.OpenExisting(MapName, MemoryMappedFileRights.Read);
                _view = _file.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                _sessionInfoUpdate = -1;
                return true;
            }
            catch (System.IO.FileNotFoundException)
            {
                return false; // iRacing not running
            }
        }

        private void ReadSessionInfo(MemoryMappedViewAccessor view)
        {
            var len = view.ReadInt32(16);
            var offset = view.ReadInt32(20);
            if (len <= 0 || offset <= 0) return;
            var bytes = new byte[len];
            view.ReadArray(offset, bytes, 0, len);
            var yaml = Encoding.GetEncoding(1252).GetString(bytes);

            _compounds.Clear();
            foreach (Match m in TyreRegex.Matches(yaml))
            {
                _compounds[int.Parse(m.Groups[1].Value)] = m.Groups[2].Value.Trim();
            }

            _carIdx.Clear();
            foreach (Match m in DriverRegex.Matches(yaml))
            {
                _carIdx[m.Groups[2].Value.Trim()] = int.Parse(m.Groups[1].Value);
            }
        }

        private void FindCompoundVariable(MemoryMappedViewAccessor view)
        {
            _compoundOffset = -1;
            var numVars = view.ReadInt32(24);
            var headerOffset = view.ReadInt32(28);
            var name = new byte[32];
            for (var k = 0; k < numVars; k++)
            {
                var b = headerOffset + k * VarHeaderSize;
                view.ReadArray(b + 16, name, 0, 32);
                if (Encoding.ASCII.GetString(name).TrimEnd('\0') != "CarIdxTireCompound") continue;
                _compoundOffset = view.ReadInt32(b + 4);
                _compoundCount = view.ReadInt32(b + 8);
                return;
            }
        }

        private void Close()
        {
            _view?.Dispose();
            _file?.Dispose();
            _view = null;
            _file = null;
            _nextOpenTry = DateTime.UtcNow.AddSeconds(5);
        }

        public void Dispose() => Close();

        // DriverTires:
        //  - TireIndex: 1
        //    TireCompoundType: "Wet"
        private static readonly Regex TyreRegex = new Regex(
            "TireIndex:\\s*(\\d+)\\s+TireCompoundType:\\s*\"?([^\"\\r\\n]+)\"?", RegexOptions.Compiled);

        // Drivers:
        //  - CarIdx: 0
        //    ... (a few lines)
        //    CarNumber: "69"
        private static readonly Regex DriverRegex = new Regex(
            "- CarIdx:\\s*(\\d+)(?:(?!- CarIdx:)[\\s\\S])*?CarNumber:\\s*\"?([^\"\\r\\n]+)\"?", RegexOptions.Compiled);
    }
}
