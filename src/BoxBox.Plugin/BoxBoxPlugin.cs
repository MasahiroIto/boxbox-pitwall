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
    }

    [PluginDescription("BoxBox: pitwall for iRacing and Le Mans Ultimate")]
    [PluginAuthor("MasahiroIto")]
    [PluginName("BoxBox")]
    public class BoxBoxPlugin : IPlugin, IDataPlugin, IWPFSettingsV2
    {
        private SimHubAdapter? _adapter;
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
            _engine = new PitwallEngine(Settings.FuelWindowLaps);
            _adapter = new SimHubAdapter(msg => SimHub.Logging.Current.Info(msg));

            // Properties for Dash Studio (for example a wheel DDU).
            this.AttachDelegate(name: "Fuel.LapsRemaining", valueProvider: () => _state.FuelLapsRemaining);
            this.AttachDelegate(name: "Fuel.PerLap", valueProvider: () => _state.FuelPerLap);
            this.AttachDelegate(name: "Fuel.ToAddToFinish", valueProvider: () => _state.FuelToAddToFinish);
            this.AttachDelegate(name: "Fuel.ToFinish", valueProvider: () => _state.FuelToFinish);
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
                var snapshot = _adapter.Convert(data.NewData);
                _state = _engine.Update(snapshot);
            }
            catch (Exception ex)
            {
                // Never take SimHub down with us; log and keep the last good state.
                SimHub.Logging.Current.Error("BoxBox: update failed", ex);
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

            _window = new PitwallWindow(() => _state);
            _window.Closed += (s, e) => _window = null;
            _window.Show();
            _window.PlaceOnMonitor(Settings.MonitorIndex);
        }

        public void CloseWindow()
        {
            _window?.Close();
            _window = null;
        }

        public void SaveSettings() => this.SaveCommonSettings("GeneralSettings", Settings);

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
