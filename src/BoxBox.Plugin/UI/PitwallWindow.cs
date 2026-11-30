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
            new GridLength(48), new GridLength(56), new GridLength(44), new GridLength(1, GridUnitType.Star),
            new GridLength(96), new GridLength(80), new GridLength(96), new GridLength(96), new GridLength(84),
        };

        private readonly Func<PitwallState> _state;
        private readonly DispatcherTimer _timer;

        private readonly TextBlock _remaining = Theme.Number("—", 30);
        private readonly TextBlock _lap = Theme.Number("—", 30);
        private readonly TextBlock _simTime = Theme.Number("—", 30);
        private readonly TextBlock _localTime = Theme.Number("—", 30);
        private readonly TextBlock _sim = Theme.Label("");
        private readonly StackPanel _rows = new StackPanel();

        private readonly TextBlock _lapsLeft = Theme.Number("—", 56, Theme.Own);
        private readonly TextBlock _fuel = Theme.Number("—", 30);
        private readonly TextBlock _perLap = Theme.Number("—", 30);
        private readonly TextBlock _toAdd = Theme.Number("—", 30);
        private readonly TextBlock _toFinish = Theme.Number("—", 30);
        private readonly TextBlock _lapsToGo = Theme.Number("—", 30);

        public PitwallWindow(Func<PitwallState> state)
        {
            _state = state;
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

            var fuel = BuildFuelPanel();
            DockPanel.SetDock(fuel, Dock.Right);
            root.Children.Add(fuel);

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
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Height = 56 };
            bar.Children.Add(HeaderItem("Remaining", _remaining));
            bar.Children.Add(HeaderItem("Lap", _lap));
            bar.Children.Add(HeaderItem("Sim time", _simTime));
            bar.Children.Add(HeaderItem("Local", _localTime));
            var simBox = new Border { Padding = new Thickness(24, 0, 24, 0), Child = _sim };
            bar.Children.Add(simBox);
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
            string[] names = { "Pos", "No", "Tyre", "Team", "Gap", "Int", "Last", "Best", "Pit · Last" };
            for (var i = 0; i < names.Length; i++)
            {
                var t = Theme.Label(names[i], 14);
                if (i >= 4) t.TextAlignment = TextAlignment.Right;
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

        private UIElement BuildFuelPanel()
        {
            var panel = new StackPanel { Width = 400 };
            panel.Children.Add(SectionTitle("Fuel"));

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (var i = 0; i < 3; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddCell(grid, 0, 0, "Laps left", _lapsLeft);
            AddCell(grid, 0, 1, "Laps to go", _lapsToGo);
            AddCell(grid, 1, 0, "Fuel", _fuel);
            AddCell(grid, 1, 1, "Per lap", _perLap);
            AddCell(grid, 2, 0, "Add to finish", _toAdd);
            AddCell(grid, 2, 1, "To finish", _toFinish);
            panel.Children.Add(grid);

            var note = new TextBlock
            {
                Text = "直近の周回の平均で計算。ピットレーンを通った周は除外",
                Foreground = Theme.Dim,
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(16, 10, 16, 10),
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
            _lap.Text = s.PlayerLap > 0 ? s.PlayerLap.ToString(inv) : "—";
            _simTime.Text = Formatting.TimeOfDay(s.SimTimeOfDaySec);
            _localTime.Text = DateTime.Now.ToString("HH:mm:ss", inv);
            _sim.Text = (s.SimName + "  " + s.TrackName).Trim().ToUpperInvariant();

            _lapsLeft.Text = s.FuelLapsRemaining?.ToString("0.0", inv) ?? "—";
            _lapsToGo.Text = s.LapsToGo?.ToString("0.0", inv) ?? "—";
            _fuel.Text = Formatting.Liters(s.FuelLiters);
            _perLap.Text = Formatting.Liters(s.FuelPerLap);
            _toAdd.Text = Formatting.Liters(s.FuelToAddToFinish, signed: true);
            _toFinish.Text = Formatting.Liters(s.FuelToFinish);

            _rows.Children.Clear();
            foreach (var row in s.Rows) _rows.Children.Add(BuildRow(row));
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
            Add(g, 2, TyreBadge(r.Tyre, me));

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
            Add(g, 3, team);

            Add(g, 4, Theme.Number(r.GapText, 20, ink, TextAlignment.Right));
            var intColor = me ? ink
                : r.IntervalTrend == IntervalTrend.Closing ? Theme.Closing
                : r.IntervalTrend == IntervalTrend.Opening ? Theme.Opening
                : ink;
            Add(g, 5, Theme.Number(r.IntervalText, 20, intColor, TextAlignment.Right));

            var last = r.InPitLane && r.PitElapsedSec != null
                ? Theme.Number("PIT " + r.PitElapsedSec.Value.ToString("0.0", inv) + "s", 20, Theme.Pit, TextAlignment.Right)
                : Theme.Number(r.LastLapText, 20, ink, TextAlignment.Right);
            Add(g, 6, last);

            var bestColor = me ? ink : r.IsClassBest ? Theme.OverallBest : ink;
            Add(g, 7, Theme.Number(r.BestLapText, 20, bestColor, TextAlignment.Right));
            Add(g, 8, Theme.Number(r.PitText, 20, dim, TextAlignment.Right));

            return new Border
            {
                MinHeight = 46,
                Background = me ? Theme.Own : r.InPitLane ? Theme.PitRow : Brushes.Transparent,
                BorderBrush = Theme.RowRule,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = g,
            };
        }

        private static UIElement TyreBadge(TyreType tyre, bool me)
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
                    Text = wet ? "W" : "D",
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
