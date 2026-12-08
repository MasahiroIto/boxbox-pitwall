using System;
using System.Linq;
using System.Windows.Media;
using BoxBox.Core;
using BoxBox.Plugin.UI;
using GameReaderCommon;
using SimHub.Plugins;

namespace BoxBox.Plugin
{
    /// <summary>Settings saved by SimHub between runs.</summary>
    public class BoxBoxSettings
    {
        /// <summary>Monitor for the pitwall window, 0 = first monitor.</summary>
        public int MonitorIndex { get; set; } = 1;

        /// <summary>Open the pitwall window when SimHub starts.</summary>
        public bool OpenOnStart { get; set; }

        /// <summary>Laps used for the fuel average.</summary>
        public int FuelWindowLaps { get; set; } = 5;

        /// <summary>Flip the track map left to right, for sims whose axes come out mirrored.</summary>
        public bool MirrorMap { get; set; }

        /// <summary>Seconds a pit stop costs, used for the pit exit prediction until a stop is measured.</summary>
        public double PitLossSec { get; set; } = 60;
    }

    [PluginDescription("BoxBox: pitwall for iRacing and Le Mans Ultimate")]
    [PluginAuthor("MasahiroIto")]
    [PluginName("BoxBox")]
    public class BoxBoxPlugin : IPlugin, IDataPlugin, IWPFSettingsV2
    {
        private SimHubAdapter? _adapter;
        private TrackMapStore? _maps;
        private string _mapKey = "";
        private bool _mapSaved;
        private PitLossStore? _pitLosses;
        private int _pitLossesSaved;
        private PitwallEngine _engine = new PitwallEngine();
        private volatile PitwallState _state = PitwallState.Empty;
        private PitwallWindow? _window;

        public BoxBoxSettings Settings { get; private set; } = new BoxBoxSettings();

        public PluginManager PluginManager { get; set; } = null!;

        public ImageSource? PictureIcon => null;

        public string LeftMenuTitle => "BoxBox";

        /// <summary>Latest state, safe to read from the UI thread.</summary>
        public PitwallState State => _state;

        public void Init(PluginManager pluginManager)
        {
            SimHub.Logging.Current.Info("BoxBox: starting");
            Settings = this.ReadCommonSettings<BoxBoxSettings>("GeneralSettings", () => new BoxBoxSettings());
            _engine = new PitwallEngine(Settings.FuelWindowLaps) { DefaultPitLossSec = Settings.PitLossSec };
            _adapter = new SimHubAdapter(msg => SimHub.Logging.Current.Info(msg), name => pluginManager.GetPropertyValue(name));
            _maps = new TrackMapStore(msg => SimHub.Logging.Current.Info(msg));
            _pitLosses = new PitLossStore(msg => SimHub.Logging.Current.Info(msg));

            // Properties for Dash Studio (for example a wheel DDU).
            this.AttachDelegate(name: "Fuel.LapsRemaining", valueProvider: () => _state.FuelLapsRemaining);
            this.AttachDelegate(name: "Fuel.PerLap", valueProvider: () => _state.FuelPerLap);
            this.AttachDelegate(name: "Fuel.ToAddToFinish", valueProvider: () => _state.FuelToAddToFinish);
            this.AttachDelegate(name: "Fuel.ToFinish", valueProvider: () => _state.FuelToFinish);
            this.AttachDelegate(name: "Fuel.AddNow", valueProvider: () => _state.FuelAddNow);
            this.AttachDelegate(name: "Fuel.StopsToFinish", valueProvider: () => _state.StopsToFinish);
            this.AttachDelegate(name: "Fuel.PitWindowOpenLap", valueProvider: () => _state.PitWindowOpenLap);
            this.AttachDelegate(name: "Fuel.PitWindowCloseLap", valueProvider: () => _state.PitWindowCloseLap);
            this.AttachDelegate(name: "Pit.ExitPosition", valueProvider: () => _state.PitExit?.ClassPosition);
            this.AttachDelegate(name: "Pit.LossSec", valueProvider: () => _state.PitExit?.LossSec);
            this.AttachDelegate(name: "Incidents.Player", valueProvider: () => _state.PlayerIncidents);
            this.AttachDelegate(name: "Incidents.Team", valueProvider: () => _state.TeamIncidents);
            this.AttachDelegate(name: "Race.LapsToGo", valueProvider: () => _state.LapsToGo);
            this.AttachDelegate(name: "Timing.Ahead.Interval", valueProvider: () => IntervalAround(-1));
            this.AttachDelegate(name: "Timing.Behind.Interval", valueProvider: () => IntervalAround(+1));

            if (Settings.OpenOnStart) OpenWindow();
        }

        public void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            if (!data.GameRunning || data.NewData == null || _adapter == null) return;

            try
            {
                var snapshot = _adapter.Convert(data, data.NewData);
                _state = _engine.Update(snapshot);
                SyncTrackMap(snapshot);
                SyncPitLoss();
            }
            catch (Exception ex)
            {
                // Never take SimHub down with us; log and keep the last good state.
                SimHub.Logging.Current.Error("BoxBox: update failed", ex);
            }
        }

        /// <summary>
        /// When the track changes, load an outline: BoxBox's own saved one first, then SimHub's
        /// map record. Without either, the engine learns one from the player's first clean lap
        /// and it is saved once.
        /// </summary>
        private void SyncTrackMap(BoxBox.Core.Model.SessionSnapshot s)
        {
            if (_maps == null) return;
            var key = _engine.SessionKey;
            if (key != _mapKey)
            {
                _mapKey = key;
                _mapSaved = false;
                var saved = _maps.Load(key);
                if (saved != null) _engine.Map.Load(saved);
                else _maps.LoadFromSimHub(_engine.Map, s.SimName, new[] { s.TrackId, s.TrackName });
            }

            if (!_mapSaved && _engine.Map.RecordedNow)
            {
                _mapSaved = true;
                _maps.Save(key, _engine.Map.Points);
            }
        }

        /// <summary>
        /// Give the engine the pit loss remembered for this track, and save every stop measured
        /// in this session. Runs right after the map sync, which already noticed a track change.
        /// </summary>
        private string _pitLossKey = "";

        private void SyncPitLoss()
        {
            if (_pitLosses == null) return;
            var key = _engine.SessionKey;
            if (key != _pitLossKey)
            {
                _pitLossKey = key;
                _pitLossesSaved = 0;
                _engine.TrackPitLossSec = _pitLosses.Get(key);
            }

            if (_engine.PitLossMeasurements > _pitLossesSaved && _engine.MeasuredPitLossSec is double measured)
            {
                _pitLossesSaved = _engine.PitLossMeasurements;
                _pitLosses.Add(key, measured);
                _engine.TrackPitLossSec = _pitLosses.Get(key);
            }
        }

        public void End(PluginManager pluginManager)
        {
            this.SaveCommonSettings("GeneralSettings", Settings);
            CloseWindow();
        }

        public System.Windows.Controls.Control GetWPFSettingsControl(PluginManager pluginManager) =>
            new SettingsControl(this);

        /// <summary>Open the pitwall window on the monitor in the settings, or bring it to the front.</summary>
        public void OpenWindow()
        {
            if (_window != null)
            {
                _window.PlaceOnMonitor(Settings.MonitorIndex);
                _window.Activate();
                return;
            }

            _window = new PitwallWindow(() => _state, () => Settings.MirrorMap);
            _window.Closed += (s, e) => _window = null;
            _window.Show();
            _window.PlaceOnMonitor(Settings.MonitorIndex);
        }

        public void CloseWindow()
        {
            _window?.Close();
            _window = null;
        }

        public void SaveSettings()
        {
            _engine.DefaultPitLossSec = Settings.PitLossSec;
            this.SaveCommonSettings("GeneralSettings", Settings);
        }

        /// <summary>Interval to the car ahead (-1) or behind (+1) the player, in seconds.</summary>
        private double? IntervalAround(int offset)
        {
            var rows = _state.Rows;
            var me = rows.ToList().FindIndex(r => r.IsPlayer);
            if (me < 0) return null;
            if (offset < 0) return rows[me].IntervalSec;
            var behind = me + 1;
            return behind < rows.Count ? rows[behind].IntervalSec : null;
        }
    }
}
