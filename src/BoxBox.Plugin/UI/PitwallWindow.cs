using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BoxBox.Core;
using BoxBox.Core.Model;
using BoxBox.Core.Timing;

namespace BoxBox.Plugin.UI
{
    /// <summary>
    /// Full-screen pitwall for the secondary monitor: header, timing table, fuel.
    /// Built in code so that the layout matches the screen design closely and stays in one place.
    /// Refreshes five times a second from the latest state; the sim thread never touches the UI.
    /// </summary>
    internal sealed class PitwallWindow : Window
    {
        private static readonly GridLength[] Columns =
        {
            new GridLength(48), new GridLength(56), new GridLength(44), new GridLength(130), new GridLength(1, GridUnitType.Star),
            new GridLength(96), new GridLength(80), new GridLength(96), new GridLength(96), new GridLength(84),
        };

        private readonly Func<PitwallState> _state;
        private readonly Func<bool> _mirrorMap;
        private readonly DispatcherTimer _timer;

        private readonly TextBlock _remaining = Theme.Number("—", 30);
        private readonly TextBlock _lap = Theme.Number("—", 30);
        private readonly TextBlock _simTime = Theme.Number("—", 30);
        private readonly TextBlock _localTime = Theme.Number("—", 30);
        private readonly TextBlock _incidents = Theme.Number("—", 30);
        private readonly UIElement _incidentsItem;
        private readonly TextBlock _sim = Theme.Label("");
        private readonly Border _flag = new Border { Width = 280 };
        private readonly TextBlock _flagText = new TextBlock
        {
            FontFamily = Theme.Labels,
            FontWeight = FontWeights.Bold,
            FontSize = 26,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        private readonly StackPanel _rows = new StackPanel();
        private readonly TrackMapView _map = new TrackMapView();

        private readonly TextBlock _lapsLeft = Theme.Number("—", 56, Theme.Own);
        private readonly TextBlock _fuel = Theme.Number("—", 30);
        private readonly TextBlock _perLap = Theme.Number("—", 30);
        private readonly TextBlock _addNow = Theme.Number("—", 30);
        private readonly TextBlock _stops = Theme.Number("—", 30);
        private readonly TextBlock _stintLaps = Theme.Number("—", 30);
        private readonly TextBlock _window = Theme.Number("—", 30);
        private readonly TextBlock _toFinish = Theme.Number("—", 30);
        private readonly TextBlock _totalToAdd = Theme.Number("—", 30);
        private readonly TextBlock _lapsToGo = Theme.Number("—", 30);

        public PitwallWindow(Func<PitwallState> state, Func<bool> mirrorMap)
        {
            _state = state;
            _mirrorMap = mirrorMap;
            _incidentsItem = HeaderItem("Inc", _incidents);
            _flag.Child = _flagText;
            Title = "BoxBox";
            Background = Theme.Background;
            Foreground = Theme.Text;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = true;
            Width = 1280;
            Height = 720;
            FontFamily = Theme.Body;

            var root = new DockPanel();
            var header = BuildHeader();
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var side = BuildSidePanel();
            DockPanel.SetDock(side, Dock.Right);
            root.Children.Add(side);

            root.Children.Add(BuildTimingPanel());
            Content = root;

            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };

            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
            _timer.Tick += (s, e) => Refresh();
            _timer.Start();
            Closed += (s, e) => _timer.Stop();
        }

        /// <summary>Move to the given monitor (0 = first) and fill it.</summary>
        public void PlaceOnMonitor(int index)
        {
            var screens = System.Windows.Forms.Screen.AllScreens;
            if (screens.Length == 0) return;
            var screen = screens[Math.Max(0, Math.Min(index, screens.Length - 1))];

            // Screen bounds are in device pixels; WPF positions are in device-independent units.
            var toDip = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            var topLeft = toDip.Transform(new Point(screen.Bounds.Left, screen.Bounds.Top));
            var size = toDip.Transform(new Point(screen.Bounds.Width, screen.Bounds.Height));

            WindowState = WindowState.Normal;
            Left = topLeft.X;
            Top = topLeft.Y;
            Width = size.X;
            Height = size.Y;
            WindowState = WindowState.Maximized;
        }

        private UIElement BuildHeader()
        {
            var items = new StackPanel { Orientation = Orientation.Horizontal };
            items.Children.Add(HeaderItem("Remaining", _remaining));
            items.Children.Add(HeaderItem("Lap", _lap));
            items.Children.Add(_incidentsItem);
            items.Children.Add(HeaderItem("Sim time", _simTime));
            items.Children.Add(HeaderItem("Local", _localTime));
            var simBox = new Border { Padding = new Thickness(24, 0, 24, 0), Child = _sim };
            items.Children.Add(simBox);

            var bar = new DockPanel { Height = 56, LastChildFill = true };
            DockPanel.SetDock(_flag, Dock.Right);
            bar.Children.Add(_flag);
            bar.Children.Add(items);
            return new Border { BorderBrush = Theme.Rule, BorderThickness = new Thickness(0, 0, 0, 1), Child = bar };
        }

        private static UIElement HeaderItem(string label, TextBlock value)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var l = Theme.Label(label);
            l.Margin = new Thickness(0, 0, 10, 0);
            panel.Children.Add(l);
            panel.Children.Add(value);
            return new Border
            {
                Padding = new Thickness(24, 0, 24, 0),
                BorderBrush = Theme.Rule,
                BorderThickness = new Thickness(0, 0, 1, 0),
                Child = panel,
            };
        }

        private UIElement BuildTimingPanel()
        {
            var panel = new DockPanel();
            var title = SectionTitle("Timing");
            DockPanel.SetDock(title, Dock.Top);
            panel.Children.Add(title);

            var head = RowGrid();
            string[] names = { "Pos", "No", "Tyre", "Car", "Team", "Gap", "Int", "Last", "Best", "Pit · Last" };
            for (var i = 0; i < names.Length; i++)
            {
                var t = Theme.Label(names[i], 14);
                if (i >= 5) t.TextAlignment = TextAlignment.Right;
                Grid.SetColumn(t, i);
                head.Children.Add(t);
            }

            var headBorder = new Border
            {
                Height = 34,
                BorderBrush = Theme.Rule,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = head,
            };
            DockPanel.SetDock(headBorder, Dock.Top);
            panel.Children.Add(headBorder);

            panel.Children.Add(new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                Content = _rows,
            });

            return new Border { BorderBrush = Theme.Rule, BorderThickness = new Thickness(0, 0, 1, 0), Child = panel };
        }

        /// <summary>Right column: track map on top, fuel and stint plan below.</summary>
        private UIElement BuildSidePanel()
        {
            var side = new DockPanel { Width = 520 };
            var fuel = BuildFuelPanel();
            DockPanel.SetDock(fuel, Dock.Bottom);
            side.Children.Add(fuel);

            var mapTitle = SectionTitle("Track");
            DockPanel.SetDock(mapTitle, Dock.Top);
            side.Children.Add(mapTitle);
            side.Children.Add(_map);
            return side;
        }

        private UIElement BuildFuelPanel()
        {
            var panel = new StackPanel();
            var title = SectionTitle("Fuel · Stint");
            title.BorderThickness = new Thickness(0, 1, 0, 1);
            panel.Children.Add(title);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (var i = 0; i < 5; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddCell(grid, 0, 0, "Laps left", _lapsLeft);
            AddCell(grid, 0, 1, "Laps to go", _lapsToGo);
            AddCell(grid, 1, 0, "Fuel", _fuel);
            AddCell(grid, 1, 1, "Per lap", _perLap);
            AddCell(grid, 2, 0, "Add now", _addNow);
            AddCell(grid, 2, 1, "Stops", _stops);
            AddCell(grid, 3, 0, "Full tank", _stintLaps);
            AddCell(grid, 3, 1, "Box window", _window);
            AddCell(grid, 4, 0, "To finish", _toFinish);
            AddCell(grid, 4, 1, "Total to add", _totalToAdd);
            panel.Children.Add(grid);

            var note = new TextBlock
            {
                Text = "直近の周回の平均で計算(ピット周は除外)。Add now はいま入った場合の給油量で、タンク容量が上限。Box window はその周の終わりにピットインすれば残りの回数で完走できる範囲",
                Foreground = Theme.Dim,
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(16, 8, 16, 8),
            };
            panel.Children.Add(note);
            return panel;
        }

        private static void AddCell(Grid grid, int row, int col, string label, TextBlock value)
        {
            var stack = new StackPanel();
            stack.Children.Add(Theme.Label(label));
            stack.Children.Add(value);
            var cell = new Border
            {
                Padding = new Thickness(16, 12, 16, 12),
                BorderBrush = Theme.Rule,
                BorderThickness = new Thickness(0, 0, col == 0 ? 1 : 0, 1),
                Child = stack,
            };
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, col);
            grid.Children.Add(cell);
        }

        private static Border SectionTitle(string text)
        {
            var t = Theme.Label(text, 18);
            t.Foreground = Theme.Text;
            return new Border
            {
                Height = 44,
                Padding = new Thickness(14, 0, 14, 0),
                BorderBrush = Theme.Rule,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = t,
            };
        }

        private static Grid RowGrid()
        {
            var g = new Grid { Margin = new Thickness(14, 0, 14, 0) };
            foreach (var w in Columns) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            return g;
        }

        private void Refresh()
        {
            var s = _state();
            var inv = CultureInfo.InvariantCulture;

            _remaining.Text = Formatting.Clock(s.SessionTimeLeftSec);
            _lap.Text = s.PlayerLap <= 0 ? "—"
                : s.TotalLaps is int total ? s.PlayerLap.ToString(inv) + "/" + total.ToString(inv)
                : s.PlayerLap.ToString(inv);
            _simTime.Text = Formatting.TimeOfDay(s.SimTimeOfDaySec);
            _localTime.Text = DateTime.Now.ToString("HH:mm:ss", inv);
            _sim.Text = (s.SimName + "  " + s.TrackName).Trim().ToUpperInvariant();

            // Incidents are iRacing only; in a team race the team total matters for the limit.
            _incidentsItem.Visibility = s.PlayerIncidents == null ? Visibility.Collapsed : Visibility.Visible;
            _incidents.Text = s.PlayerIncidents == null ? "—"
                : s.TeamIncidents is int team && team != s.PlayerIncidents
                    ? s.PlayerIncidents.Value.ToString(inv) + "x  T " + team.ToString(inv) + "x"
                    : s.PlayerIncidents.Value.ToString(inv) + "x";

            ShowFlag(s.Flag);
            _map.Update(s, _mirrorMap());

            _lapsLeft.Text = s.FuelLapsRemaining?.ToString("0.0", inv) ?? "—";
            _lapsToGo.Text = s.LapsToGo?.ToString("0.0", inv) ?? "—";
            _fuel.Text = Formatting.Liters(s.FuelLiters);
            _perLap.Text = Formatting.Liters(s.FuelPerLap);
            _addNow.Text = s.FuelAddNow != null ? Formatting.Liters(s.FuelAddNow, signed: true) : Formatting.Liters(s.FuelToAddToFinish, signed: true);
            _stops.Text = s.StopsToFinish?.ToString(inv) ?? "—";
            _stintLaps.Text = s.FullTankLaps?.ToString("0.0", inv) ?? "—";
            _window.Text = s.PitWindowOpenLap is int open && s.PitWindowCloseLap is int close
                ? (open > close ? "—" : "L" + open.ToString(inv) + "–" + close.ToString(inv))
                : s.StopsToFinish == 0 ? "NO STOP" : "—";
            _window.Foreground = s.PitWindowOpenLap is int o && o <= s.PlayerLap ? Theme.FlagGreen : Theme.Text;
            _toFinish.Text = Formatting.Liters(s.FuelToFinish);
            _totalToAdd.Text = Formatting.Liters(s.FuelToAddToFinish, signed: true);

            _rows.Children.Clear();
            foreach (var row in s.Rows) _rows.Children.Add(BuildRow(row));
        }

        private void ShowFlag(FlagState flag)
        {
            Brush back, ink;
            string text;
            switch (flag)
            {
                case FlagState.Green: back = Theme.FlagGreen; ink = Theme.Background; text = "GREEN"; break;
                case FlagState.Blue: back = Theme.FlagBlue; ink = Theme.FlagWhite; text = "BLUE"; break;
                case FlagState.White: back = Theme.FlagWhite; ink = Theme.Background; text = "WHITE"; break;
                case FlagState.Yellow: back = Theme.FlagYellow; ink = Theme.Background; text = "YELLOW"; break;
                case FlagState.Debris: back = Theme.FlagYellow; ink = Theme.FlagRed; text = "DEBRIS"; break;
                case FlagState.FullCourseYellow: back = Theme.FlagYellow; ink = Theme.Background; text = "FCY / CAUTION"; break;
                case FlagState.Black: back = Theme.FlagBlack; ink = Theme.FlagWhite; text = "BLACK"; break;
                case FlagState.Red: back = Theme.FlagRed; ink = Theme.FlagWhite; text = "RED"; break;
                case FlagState.Checkered: back = Theme.FlagWhite; ink = Theme.Background; text = "CHEQUERED"; break;
                default: back = Brushes.Transparent; ink = Theme.Dim; text = "NO FLAG"; break;
            }

            _flag.Background = back;
            _flag.BorderBrush = flag == FlagState.Black ? Theme.FlagWhite : Theme.Rule;
            _flag.BorderThickness = new Thickness(1, 0, 0, 0);
            _flagText.Foreground = ink;
            _flagText.Text = text;
        }

        private static UIElement BuildRow(TimingRow r)
        {
            var me = r.IsPlayer;
            var ink = me ? Theme.Background : Theme.Text;
            var dim = me ? Theme.Background : Theme.Dim;
            var inv = CultureInfo.InvariantCulture;

            var g = RowGrid();
            Add(g, 0, Theme.Number(r.ClassPosition > 0 ? r.ClassPosition.ToString(inv) : "—", 22, ink));
            Add(g, 1, Theme.Number(r.Number, 20, dim));
            Add(g, 2, TyreBadge(r.Tyre, r.TyreLetter, me));
            Add(g, 3, new TextBlock { Text = r.Make.ToUpperInvariant(), FontFamily = Theme.Labels, FontWeight = FontWeights.SemiBold, FontSize = 17, Foreground = dim, TextTrimming = TextTrimming.CharacterEllipsis });

            var team = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (r.InPitLane)
            {
                team.Children.Add(new Border
                {
                    Background = Theme.Pit,
                    Padding = new Thickness(8, 2, 8, 2),
                    Margin = new Thickness(0, 0, 10, 0),
                    Child = new TextBlock { Text = "IN PIT", FontFamily = Theme.Labels, FontWeight = FontWeights.Bold, FontSize = 16, Foreground = Theme.Background },
                });
            }

            team.Children.Add(new TextBlock { Text = r.TeamName, FontSize = 18, Foreground = ink, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            Add(g, 4, team);

            Add(g, 5, Theme.Number(r.GapText, 20, ink, TextAlignment.Right));
            var intColor = me ? ink
                : r.IntervalTrend == IntervalTrend.Closing ? Theme.Closing
                : r.IntervalTrend == IntervalTrend.Opening ? Theme.Opening
                : ink;
            Add(g, 6, Theme.Number(r.IntervalText, 20, intColor, TextAlignment.Right));

            var last = r.InPitLane && r.PitElapsedSec != null
                ? Theme.Number("PIT " + r.PitElapsedSec.Value.ToString("0.0", inv) + "s", 20, Theme.Pit, TextAlignment.Right)
                : Theme.Number(r.LastLapText, 20, ink, TextAlignment.Right);
            Add(g, 7, last);

            var bestColor = me ? ink : r.IsClassBest ? Theme.OverallBest : ink;
            Add(g, 8, Theme.Number(r.BestLapText, 20, bestColor, TextAlignment.Right));
            Add(g, 9, Theme.Number(r.PitText, 20, dim, TextAlignment.Right));

            return new Border
            {
                MinHeight = 46,
                Background = me ? Theme.Own : r.InPitLane ? Theme.PitRow : Brushes.Transparent,
                BorderBrush = Theme.RowRule,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = g,
            };
        }

        private static UIElement TyreBadge(TyreType tyre, string letter, bool me)
        {
            if (tyre == TyreType.Unknown) return new TextBlock();
            var wet = tyre == TyreType.Wet;
            return new Border
            {
                Width = 28,
                Height = 28,
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = wet ? Theme.Wet : Brushes.Transparent,
                BorderBrush = wet ? Theme.Wet : me ? Theme.Background : Theme.Dim,
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = string.IsNullOrEmpty(letter) ? (wet ? "W" : "D") : letter,
                    FontFamily = Theme.Labels,
                    FontWeight = FontWeights.Bold,
                    FontSize = 17,
                    Foreground = wet || me ? Theme.Background : Theme.Text,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
        }

        private static void Add(Grid g, int col, UIElement e)
        {
            if (e is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(e, col);
            g.Children.Add(e);
        }
    }
}
