using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using BoxBox.Core;
using BoxBox.Core.Model;
using BoxBox.Core.Timing;

namespace BoxBox.Plugin.UI
{
    /// <summary>
    /// Full-screen pitwall for the secondary monitor: header, timing table, track map, fuel and stint.
    /// Built in code so that the layout stays in one place. Refreshes five times a second from
    /// the latest state; the sim thread never touches the UI.
    /// </summary>
    internal sealed class PitwallWindow : Window
    {
        // Class stripe, Pos, No, Tyre, Car, Team, Gap, Int, Last, Best, Pit.
        private static readonly GridLength[] Columns =
        {
            new GridLength(5), new GridLength(58), new GridLength(58), new GridLength(46), new GridLength(130),
            new GridLength(1, GridUnitType.Star),
            new GridLength(104), new GridLength(84), new GridLength(108), new GridLength(118), new GridLength(96),
        };

        private const double Gap = 10;

        private readonly Func<PitwallState> _state;
        private readonly Func<bool> _mirrorMap;
        private readonly DispatcherTimer _timer;

        private readonly TextBlock _remaining = Theme.Number("—", 32);
        private readonly TextBlock _lap = Theme.Number("—", 32);
        private readonly TextBlock _simTime = Theme.Number("—", 32);
        private readonly TextBlock _localTime = Theme.Number("—", 32);
        private readonly TextBlock _incidents = Theme.Number("—", 32);
        private readonly TextBlock _teamIncidents = Theme.Number("", 18, Theme.Dim);
        private readonly UIElement _incidentsItem;
        private readonly TextBlock _sim = Theme.Label("", 14);
        private readonly Border _flag = new Border { Width = 300, Margin = new Thickness(0, 0, -14, 0) };
        private readonly TextBlock _flagText = new TextBlock
        {
            FontFamily = Theme.Labels,
            FontWeight = FontWeights.Bold,
            FontSize = 28,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            RenderTransform = new SkewTransform(14, 0),
        };

        private readonly TextBlock _timingInfo = Theme.Label("", 14);
        private readonly TextBlock _trackInfo = Theme.Label("", 14);
        private readonly StackPanel _rows = new StackPanel();
        private readonly TrackMapView _map = new TrackMapView();

        private readonly TextBlock _lapsLeft = Theme.Number("—", 64, Theme.Own);
        private readonly TextBlock _lapsToGo = Theme.Number("—", 40);
        private readonly Border _tankBar = new Border { CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TextBlock _tankText = Theme.Label("", 12);
        private readonly TextBlock _fuel = Theme.Number("—", 28);
        private readonly TextBlock _perLap = Theme.Number("—", 28);
        private readonly TextBlock _addNow = Theme.Number("—", 28);
        private readonly TextBlock _stops = Theme.Number("—", 28);
        private readonly TextBlock _stintLaps = Theme.Number("—", 28);
        private readonly TextBlock _window = Theme.Number("—", 28);
        private readonly Border _windowPill = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 1, 8, 1), HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TextBlock _toFinish = Theme.Number("—", 28);
        private readonly TextBlock _totalToAdd = Theme.Number("—", 28);
        private readonly TextBlock _pitExit = Theme.Number("—", 28, Theme.Own);
        private readonly TextBlock _pitExitDetail = Theme.Label("", 12);
        private readonly TextBlock _pitLoss = Theme.Number("—", 28);
        private readonly TextBlock _pitLossSource = Theme.Label("", 12);

        public PitwallWindow(Func<PitwallState> state, Func<bool> mirrorMap)
        {
            _state = state;
            _mirrorMap = mirrorMap;
            Title = "BoxBox";
            Background = Theme.Window;
            Foreground = Theme.Text;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = true;
            Width = 1280;
            Height = 720;
            FontFamily = Theme.Body;

            var incidents = new StackPanel { Orientation = Orientation.Horizontal };
            incidents.Children.Add(_incidents);
            _teamIncidents.Margin = new Thickness(10, 8, 0, 0);
            incidents.Children.Add(_teamIncidents);
            _incidentsItem = HeaderItem("Incidents", incidents);
            _flag.Child = _flagText;
            _windowPill.Child = _window;

            var root = new DockPanel { Margin = new Thickness(Gap) };
            var header = BuildHeader();
            header.Margin = new Thickness(0, 0, 0, Gap);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var side = BuildSidePanel();
            side.Margin = new Thickness(Gap, 0, 0, 0);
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

        // ---------------------------------------------------------------- layout

        private FrameworkElement BuildHeader()
        {
            var items = new StackPanel { Orientation = Orientation.Horizontal };
            items.Children.Add(HeaderItem("Remaining", _remaining));
            items.Children.Add(HeaderItem("Lap", _lap));
            items.Children.Add(_incidentsItem);
            items.Children.Add(HeaderItem("Sim time", _simTime));
            items.Children.Add(HeaderItem("Local", _localTime));

            var bar = new DockPanel { Height = 72, LastChildFill = true, ClipToBounds = true };
            var brand = BrandBlock();
            DockPanel.SetDock(brand, Dock.Left);
            bar.Children.Add(brand);
            DockPanel.SetDock(_flag, Dock.Right);
            bar.Children.Add(_flag);
            _sim.Margin = new Thickness(0, 0, 24, 0);
            _sim.Foreground = Theme.Faint;
            DockPanel.SetDock(_sim, Dock.Right);
            bar.Children.Add(_sim);
            bar.Children.Add(items);

            return Card(bar);
        }

        /// <summary>Red slanted "BOXBOX" block at the left of the header.</summary>
        private static UIElement BrandBlock()
        {
            var text = new TextBlock
            {
                Text = "BOXBOX",
                FontFamily = Theme.Numbers,
                FontWeight = FontWeights.Bold,
                FontStyle = FontStyles.Italic,
                FontSize = 30,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                RenderTransform = new SkewTransform(14, 0),
            };
            var sub = new TextBlock
            {
                Text = "PITWALL",
                FontFamily = Theme.Labels,
                FontWeight = FontWeights.SemiBold,
                FontSize = 11,
                Foreground = Theme.WithOpacity(Brushes.White, 0.75),
                HorizontalAlignment = HorizontalAlignment.Center,
                RenderTransform = new SkewTransform(14, 0),
            };
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(text);
            stack.Children.Add(sub);
            return new Border
            {
                Width = 210,
                Margin = new Thickness(-16, 0, 18, 0),
                Background = Theme.Brand,
                RenderTransform = new SkewTransform(-14, 0),
                RenderTransformOrigin = new Point(0.5, 0.5),
                Child = stack,
            };
        }

        private static UIElement HeaderItem(string label, UIElement value)
        {
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var l = Theme.Label(label, 12);
            l.Foreground = Theme.Faint;
            stack.Children.Add(l);
            stack.Children.Add(value);
            return new Border
            {
                Padding = new Thickness(22, 0, 22, 0),
                BorderBrush = Theme.Rule,
                BorderThickness = new Thickness(0, 0, 1, 0),
                Margin = new Thickness(0, 8, 0, 8),
                Child = stack,
            };
        }

        private UIElement BuildTimingPanel()
        {
            var panel = new DockPanel();
            var title = SectionTitle("Timing", _timingInfo);
            DockPanel.SetDock(title, Dock.Top);
            panel.Children.Add(title);

            var head = RowGrid();
            string[] names = { "", "Pos", "No", "Tyre", "Car", "Team", "Gap", "Int", "Last", "Best", "Pit · Last" };
            for (var i = 0; i < names.Length; i++)
            {
                var t = Theme.Label(names[i], 12);
                t.Foreground = Theme.Faint;
                if (i == 1) t.Margin = new Thickness(10, 0, 0, 0);
                if (i >= 6) t.TextAlignment = TextAlignment.Right;
                Grid.SetColumn(t, i);
                head.Children.Add(t);
            }

            var headBorder = new Border
            {
                Height = 30,
                Background = Theme.Background,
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

            return Card(panel);
        }

        /// <summary>Right column: track map on top, fuel and stint plan below.</summary>
        private FrameworkElement BuildSidePanel()
        {
            var side = new DockPanel { Width = 560 };
            var fuel = BuildFuelPanel();
            fuel.Margin = new Thickness(0, Gap, 0, 0);
            DockPanel.SetDock(fuel, Dock.Bottom);
            side.Children.Add(fuel);

            var map = new DockPanel();
            var mapTitle = SectionTitle("Track", _trackInfo);
            DockPanel.SetDock(mapTitle, Dock.Top);
            map.Children.Add(mapTitle);
            map.Children.Add(_map);
            side.Children.Add(Card(map));
            return side;
        }

        private FrameworkElement BuildFuelPanel()
        {
            var panel = new StackPanel();
            panel.Children.Add(SectionTitle("Fuel · Stint", null));

            // Hero: laps the tank lasts, with the tank level as a bar, next to laps to go.
            var hero = new Grid { Margin = new Thickness(18, 10, 18, 6) };
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star) });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var left = new StackPanel();
            left.Children.Add(Theme.Label("Laps in tank", 13));
            left.Children.Add(_lapsLeft);
            var track = new Grid { Height = 8, Margin = new Thickness(0, 2, 24, 4) };
            track.Children.Add(new Border { Background = Theme.PanelHi, CornerRadius = new CornerRadius(3) });
            track.Children.Add(_tankBar);
            left.Children.Add(track);
            _tankText.Foreground = Theme.Faint;
            left.Children.Add(_tankText);
            hero.Children.Add(left);

            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            right.Children.Add(Theme.Label("Laps to go", 13));
            _lapsToGo.Margin = new Thickness(0, 10, 0, 0);
            right.Children.Add(_lapsToGo);
            Grid.SetColumn(right, 1);
            hero.Children.Add(right);
            panel.Children.Add(hero);

            var grid = new Grid { Margin = new Thickness(8, 0, 8, 8) };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (var i = 0; i < 5; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddCell(grid, 0, 0, "Fuel", _fuel);
            AddCell(grid, 0, 1, "Per lap", _perLap);
            AddCell(grid, 1, 0, "Add now", _addNow);
            AddCell(grid, 1, 1, "Stops", _stops);
            AddCell(grid, 2, 0, "Full tank laps", _stintLaps);
            AddCell(grid, 2, 1, "Box window", _windowPill);
            AddCell(grid, 3, 0, "To finish", _toFinish);
            AddCell(grid, 3, 1, "Total to add", _totalToAdd);
            AddCell(grid, 4, 0, "Pit exit", WithDetail(_pitExit, _pitExitDetail));
            AddCell(grid, 4, 1, "Pit loss", WithDetail(_pitLoss, _pitLossSource));
            panel.Children.Add(grid);
            return Card(panel);
        }

        /// <summary>A big value with a small note to its right, aligned on the baseline area.</summary>
        private static UIElement WithDetail(TextBlock value, TextBlock detail)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(value);
            detail.Foreground = Theme.Dim;
            detail.VerticalAlignment = VerticalAlignment.Bottom;
            detail.Margin = new Thickness(10, 0, 0, 6);
            row.Children.Add(detail);
            return row;
        }

        private static void AddCell(Grid grid, int row, int col, string label, UIElement value)
        {
            var stack = new StackPanel();
            stack.Children.Add(Theme.Label(label, 12));
            stack.Children.Add(value);
            var cell = new Border
            {
                Margin = new Thickness(4),
                Padding = new Thickness(12, 8, 12, 8),
                Background = Theme.RowAlt,
                CornerRadius = new CornerRadius(4),
                Child = stack,
            };
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, col);
            grid.Children.Add(cell);
        }

        /// <summary>Card title: red accent bar, title, and optional info on the right.</summary>
        private static Border SectionTitle(string text, TextBlock? info)
        {
            var dock = new DockPanel();
            var bar = new Rectangle { Width = 4, Height = 18, Fill = Theme.BrandSolid, RadiusX = 1, RadiusY = 1, Margin = new Thickness(0, 0, 10, 0) };
            dock.Children.Add(bar);
            if (info != null)
            {
                info.Foreground = Theme.Dim;
                DockPanel.SetDock(info, Dock.Right);
                dock.Children.Add(info);
            }

            var t = Theme.Label(text, 17);
            t.FontWeight = FontWeights.Bold;
            t.Foreground = Theme.Text;
            dock.Children.Add(t);
            return new Border
            {
                Height = 44,
                Padding = new Thickness(14, 0, 16, 0),
                BorderBrush = Theme.Rule,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = dock,
            };
        }

        private static Border Card(UIElement content) => new Border
        {
            Background = Theme.Panel,
            BorderBrush = Theme.Rule,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            ClipToBounds = true,
            Child = content,
        };

        private static Grid RowGrid()
        {
            var g = new Grid { Margin = new Thickness(0, 0, 14, 0) };
            foreach (var w in Columns) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            return g;
        }

        // ---------------------------------------------------------------- refresh

        private void Refresh()
        {
            var s = _state();
            var inv = CultureInfo.InvariantCulture;

            _remaining.Text = Formatting.Clock(s.SessionTimeLeftSec);
            _lap.Text = s.PlayerLap <= 0 ? "—"
                : s.TotalLaps is int total ? s.PlayerLap.ToString(inv) + " / " + total.ToString(inv)
                : s.PlayerLap.ToString(inv);
            _simTime.Text = Formatting.TimeOfDay(s.SimTimeOfDaySec);
            _localTime.Text = DateTime.Now.ToString("HH:mm:ss", inv);
            _sim.Text = s.SimName.ToUpperInvariant();
            _trackInfo.Text = s.TrackName.ToUpperInvariant();

            // Incidents are iRacing only; in a team race the team total matters for the limit.
            _incidentsItem.Visibility = s.PlayerIncidents == null ? Visibility.Collapsed : Visibility.Visible;
            _incidents.Text = s.PlayerIncidents is int mine ? mine.ToString(inv) + "x" : "—";
            _teamIncidents.Text = s.TeamIncidents is int team && team != s.PlayerIncidents ? "TEAM " + team.ToString(inv) + "x" : "";

            ShowFlag(s.Flag);
            _map.Update(s, _mirrorMap());
            RefreshFuel(s, inv);

            _timingInfo.Text = s.Rows.Count > 0 ? s.Rows.Count.ToString(inv) + " CARS IN CLASS" : "";
            _rows.Children.Clear();
            var exit = s.PitExit;
            var othersSeen = 0;
            var exitShown = exit == null;
            for (var i = 0; i < s.Rows.Count; i++)
            {
                var row = s.Rows[i];
                // The ghost row goes where the player would rejoin: after (position - 1) other cars.
                if (!exitShown && !row.IsPlayer && othersSeen == exit!.ClassPosition - 1)
                {
                    _rows.Children.Add(PitExitRow(exit, inv));
                    exitShown = true;
                }

                _rows.Children.Add(BuildRow(row, i));
                if (!row.IsPlayer) othersSeen++;
            }

            if (!exitShown) _rows.Children.Add(PitExitRow(exit!, inv));
        }

        /// <summary>Dashed yellow row in the table where the player would come out after a stop now.</summary>
        private static UIElement PitExitRow(Core.Timing.PitExitPrediction exit, CultureInfo inv)
        {
            var text = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 14, 0) };
            text.Children.Add(new TextBlock
            {
                Text = "▶  PIT EXIT  P" + exit.ClassPosition.ToString(inv),
                FontFamily = Theme.Labels,
                FontWeight = FontWeights.Bold,
                FontSize = 15,
                Foreground = Theme.Own,
                VerticalAlignment = VerticalAlignment.Center,
            });
            var detail = Theme.Label(ExitNeighbours(exit, inv) + "   ·   LOSS " + exit.LossSec.ToString("0.0", inv) + "s", 13);
            detail.Margin = new Thickness(18, 0, 0, 0);
            text.Children.Add(detail);

            var outline = new Rectangle
            {
                Stroke = Theme.WithOpacity(Theme.Own, 0.8),
                StrokeThickness = 1.5,
                StrokeDashArray = new DoubleCollection { 4, 3 },
                RadiusX = 4,
                RadiusY = 4,
            };
            var grid = new Grid { Height = 32, Margin = new Thickness(6, 3, 6, 3) };
            grid.Children.Add(new Border { Background = Theme.WithOpacity(Theme.Own, 0.07), CornerRadius = new CornerRadius(4) });
            grid.Children.Add(outline);
            grid.Children.Add(text);
            return grid;
        }

        private void RefreshFuel(PitwallState s, CultureInfo inv)
        {
            _lapsLeft.Text = s.FuelLapsRemaining?.ToString("0.0", inv) ?? "—";
            _lapsToGo.Text = s.LapsToGo?.ToString("0.0", inv) ?? "—";

            // Tank bar: share of the tank, coloured by how close the tank is to running dry.
            var share = s.TankCapacity is double cap && cap > 0 ? Math.Max(0, Math.Min(1, s.FuelLiters / cap)) : (double?)null;
            var lapsLeft = s.FuelLapsRemaining ?? double.MaxValue;
            _tankBar.Background = lapsLeft < 2 ? Theme.Danger : lapsLeft < 5 ? Theme.Warning : Theme.Good;
            _tankBar.Width = share is double sh ? Math.Max(0, sh * (_tankBar.Parent is FrameworkElement p ? p.ActualWidth : 0)) : 0;
            _tankText.Text = share is double sh2 ? sh2.ToString("0%", inv) + " OF TANK" : "";
            _lapsLeft.Foreground = lapsLeft < 2 ? Theme.Danger : lapsLeft < 5 ? Theme.Warning : Theme.Own;

            _fuel.Text = Formatting.Liters(s.FuelLiters);
            _perLap.Text = Formatting.Liters(s.FuelPerLap);
            _addNow.Text = s.FuelAddNow != null ? Formatting.Liters(s.FuelAddNow, signed: true) : Formatting.Liters(s.FuelToAddToFinish, signed: true);
            _stops.Text = s.StopsToFinish?.ToString(inv) ?? "—";
            _stintLaps.Text = s.FullTankLaps?.ToString("0.0", inv) ?? "—";
            _toFinish.Text = Formatting.Liters(s.FuelToFinish);
            _totalToAdd.Text = Formatting.Liters(s.FuelToAddToFinish, signed: true);

            var open = s.PitWindowOpenLap is int o && o <= s.PlayerLap;
            _window.Text = s.PitWindowOpenLap is int from && s.PitWindowCloseLap is int to
                ? (from > to ? "—" : (open ? "OPEN  " : "") + "L" + from.ToString(inv) + "–" + to.ToString(inv))
                : s.StopsToFinish == 0 ? "NO STOP" : "—";
            _windowPill.Background = open ? Theme.Good : s.StopsToFinish == 0 ? Theme.WithOpacity(Theme.Good, 0.18) : Brushes.Transparent;
            _window.Foreground = open ? Theme.Background : s.StopsToFinish == 0 ? Theme.Good : Theme.Text;
            _windowPill.Padding = open || s.StopsToFinish == 0 ? new Thickness(8, 1, 8, 1) : new Thickness(0);

            var exit = s.PitExit;
            _pitExit.Text = exit == null ? "—" : "P" + exit.ClassPosition.ToString(inv);
            _pitExitDetail.Text = exit == null ? "" : ExitNeighbours(exit, inv);
            _pitLoss.Text = exit == null ? "—" : exit.LossSec.ToString("0.0", inv) + "s";
            _pitLossSource.Text = exit == null ? ""
                : exit.LossSource == Core.Timing.PitLossSource.Measured ? "MEASURED"
                : exit.LossSource == Core.Timing.PitLossSource.Saved ? "SAVED FOR TRACK"
                : "DEFAULT";
        }

        /// <summary>"#27 +2.1 · #59 −3.4": who the player rejoins behind and in front of.</summary>
        private static string ExitNeighbours(Core.Timing.PitExitPrediction exit, CultureInfo inv)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (exit.AheadGapSec is double a) parts.Add("BEHIND #" + exit.AheadNumber + " " + a.ToString("0.0", inv));
            if (exit.BehindGapSec is double b) parts.Add("AHEAD #" + exit.BehindNumber + " " + b.ToString("0.0", inv));
            return string.Join("  ·  ", parts);
        }

        private void ShowFlag(FlagState flag)
        {
            Brush back, ink;
            string text;
            switch (flag)
            {
                case FlagState.Green: back = Theme.FlagGreen; ink = Theme.Background; text = "GREEN"; break;
                case FlagState.Blue: back = Theme.FlagBlue; ink = Theme.FlagWhite; text = "BLUE FLAG"; break;
                case FlagState.White: back = Theme.FlagWhite; ink = Theme.Background; text = "WHITE FLAG"; break;
                case FlagState.Yellow: back = Theme.FlagYellow; ink = Theme.Background; text = "YELLOW"; break;
                case FlagState.Debris: back = Theme.FlagYellow; ink = Theme.FlagRed; text = "DEBRIS"; break;
                case FlagState.FullCourseYellow: back = Theme.FlagYellow; ink = Theme.Background; text = "FULL COURSE YELLOW"; break;
                case FlagState.Black: back = Theme.FlagBlack; ink = Theme.FlagWhite; text = "BLACK FLAG"; break;
                case FlagState.Red: back = Theme.FlagRed; ink = Theme.FlagWhite; text = "RED FLAG"; break;
                case FlagState.Checkered: back = Chequer; ink = Theme.Background; text = "CHEQUERED"; break;
                default: back = Theme.PanelHi; ink = Theme.Faint; text = "NO FLAG"; break;
            }

            _flag.Background = back;
            _flag.RenderTransform = new SkewTransform(-14, 0);
            _flag.RenderTransformOrigin = new Point(0.5, 0.5);
            _flag.BorderBrush = flag == FlagState.Black ? Theme.FlagWhite : null;
            _flag.BorderThickness = new Thickness(flag == FlagState.Black ? 2 : 0);
            _flagText.Foreground = ink;
            _flagText.FontSize = text.Length > 12 ? 22 : 28;
            _flagText.Text = text;
            _flagText.Background = flag == FlagState.Checkered ? Theme.FlagWhite : null;
            _flagText.Padding = flag == FlagState.Checkered ? new Thickness(10, 0, 10, 0) : new Thickness(0);
        }

        private static readonly Brush Chequer = CreateChequer();

        private static Brush CreateChequer()
        {
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 2, 2))));
            group.Children.Add(new GeometryDrawing(Brushes.Black, null, new RectangleGeometry(new Rect(0, 0, 1, 1))));
            group.Children.Add(new GeometryDrawing(Brushes.Black, null, new RectangleGeometry(new Rect(1, 1, 1, 1))));
            var brush = new DrawingBrush(group)
            {
                TileMode = TileMode.Tile,
                Viewport = new Rect(0, 0, 24, 24),
                ViewportUnits = BrushMappingMode.Absolute,
            };
            brush.Freeze();
            return brush;
        }

        // ---------------------------------------------------------------- timing rows

        private static UIElement BuildRow(TimingRow r, int index)
        {
            var me = r.IsPlayer;
            var inv = CultureInfo.InvariantCulture;
            var ink = Theme.Text;
            var dim = me ? Theme.Text : Theme.Dim;

            var g = RowGrid();
            var stripe = new Rectangle { Fill = me ? Theme.Own : Theme.ClassBrush(r.ClassColor) };
            Grid.SetColumn(stripe, 0);
            g.Children.Add(stripe);

            Add(g, 1, PositionBadge(r.ClassPosition, me));
            Add(g, 2, Theme.Number(r.Number, 20, me ? Theme.Own : dim));
            Add(g, 3, TyreBadge(r.Tyre));
            var make = new TextBlock
            {
                Text = r.Make.ToUpperInvariant(),
                FontFamily = Theme.Labels,
                FontWeight = FontWeights.SemiBold,
                FontSize = 16,
                Foreground = dim,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Add(g, 4, make);

            var team = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (r.InPitLane)
            {
                team.Children.Add(new Border
                {
                    Background = Theme.Pit,
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(7, 1, 7, 1),
                    Margin = new Thickness(0, 0, 10, 0),
                    Child = new TextBlock { Text = "IN PIT", FontFamily = Theme.Labels, FontWeight = FontWeights.Bold, FontSize = 14, Foreground = Theme.Background },
                });
            }

            team.Children.Add(new TextBlock
            {
                Text = r.TeamName,
                FontSize = 18,
                FontWeight = me ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = ink,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            });
            Add(g, 5, team);

            Add(g, 6, Theme.Number(r.GapText, 20, r.GapText == "Leader" ? Theme.Dim : ink, TextAlignment.Right));
            var intColor = me ? ink
                : r.IntervalTrend == IntervalTrend.Closing ? Theme.Closing
                : r.IntervalTrend == IntervalTrend.Opening ? Theme.Opening
                : ink;
            Add(g, 7, Theme.Number(r.IntervalText, 20, intColor, TextAlignment.Right));

            var last = r.InPitLane && r.PitElapsedSec != null
                ? Theme.Number("PIT " + r.PitElapsedSec.Value.ToString("0.0", inv) + "s", 20, Theme.Pit, TextAlignment.Right)
                : Theme.Number(r.LastLapText, 20, r.IsPersonalBestLast ? Theme.PersonalBest : ink, TextAlignment.Right);
            Add(g, 8, last);
            Add(g, 9, BestLap(r));
            Add(g, 10, Theme.Number(r.PitText, 18, Theme.Dim, TextAlignment.Right));

            return new Border
            {
                MinHeight = 44,
                Background = me ? Theme.OwnRow : r.InPitLane ? Theme.PitRow : index % 2 == 1 ? Theme.RowAlt : Brushes.Transparent,
                BorderBrush = Theme.RowRule,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = g,
            };
        }

        private static UIElement PositionBadge(int position, bool me)
        {
            return new Border
            {
                Width = 38,
                Height = 30,
                Margin = new Thickness(10, 0, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(4),
                Background = me ? Theme.Own : Theme.PanelHi,
                Child = new TextBlock
                {
                    Text = position > 0 ? position.ToString(CultureInfo.InvariantCulture) : "—",
                    FontFamily = Theme.Numbers,
                    FontWeight = FontWeights.Bold,
                    FontSize = 19,
                    Foreground = me ? Theme.Background : Theme.Text,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
        }

        /// <summary>Best lap; the class's fastest gets a purple pill.</summary>
        private static UIElement BestLap(TimingRow r)
        {
            var text = Theme.Number(r.BestLapText, 20, r.IsClassBest ? Theme.OverallBest : Theme.Text, TextAlignment.Right);
            if (!r.IsClassBest) return text;
            return new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = Theme.OverallBestBack,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 1, 6, 1),
                Margin = new Thickness(0, 0, -6, 0),
                Child = text,
            };
        }

        /// <summary>Round tyre badge: D with a light ring for dry, solid blue W for wet.</summary>
        private static UIElement TyreBadge(TyreType tyre)
        {
            if (tyre == TyreType.Unknown) return new TextBlock();
            var wet = tyre == TyreType.Wet;
            return new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = wet ? Theme.Wet : Theme.Background,
                BorderBrush = wet ? Theme.Wet : Theme.Text,
                BorderThickness = new Thickness(2.5),
                Child = new TextBlock
                {
                    Text = wet ? "W" : "D",
                    FontFamily = Theme.Labels,
                    FontWeight = FontWeights.Bold,
                    FontSize = 14,
                    Foreground = Brushes.White,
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
