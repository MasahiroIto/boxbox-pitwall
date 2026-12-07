using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using BoxBox.Core;
using BoxBox.Core.Map;

namespace BoxBox.Plugin.UI
{
    /// <summary>
    /// Track outline with a dot per car. The outline is redrawn only when it or the size changes;
    /// the dots move on every refresh. Map coordinates are Y-up, the screen is Y-down.
    /// Cars use their class colour; the player is a larger glowing yellow dot on top.
    /// </summary>
    internal sealed class TrackMapView : Grid
    {
        private const double DotSize = 15;
        private const double OtherClassDotSize = 11;
        private const double PlayerDotSize = 22;

        private readonly Canvas _canvas = new Canvas { ClipToBounds = true };
        private readonly Polyline _edge = new Polyline
        {
            Stroke = Theme.TrackEdge,
            StrokeThickness = 16,
            StrokeLineJoin = PenLineJoin.Round,
        };
        private readonly Polyline _surface = new Polyline
        {
            Stroke = Theme.TrackSurface,
            StrokeThickness = 5,
            StrokeLineJoin = PenLineJoin.Round,
        };
        private readonly Line _startLine = new Line { Stroke = Brushes.White, StrokeThickness = 4 };
        private readonly TextBlock _message = new TextBlock
        {
            Foreground = Theme.Dim,
            FontSize = 16,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(24),
        };
        private readonly List<FrameworkElement> _dots = new List<FrameworkElement>();

        private static readonly Effect PlayerGlow = CreateGlow();

        private IReadOnlyList<MapPoint>? _drawnOutline;
        private Size _drawnSize;
        private bool _drawnMirror;
        private double _scale = 1, _offX, _offY, _minX, _maxY;

        public TrackMapView()
        {
            _canvas.Children.Add(_edge);
            _canvas.Children.Add(_surface);
            _canvas.Children.Add(_startLine);
            Children.Add(_canvas);
            Children.Add(_message);
        }

        public void Update(PitwallState s, bool mirror)
        {
            var outline = s.TrackOutline;
            if (outline.Count == 0)
            {
                _edge.Points = new PointCollection();
                _surface.Points = new PointCollection();
                _startLine.Visibility = Visibility.Collapsed;
                _drawnOutline = null;
                ClearDots();
                _message.Visibility = Visibility.Visible;
                _message.Text = s.MapRecordingProgress > 0
                    ? string.Format(CultureInfo.InvariantCulture, "コースを記録中… {0:0}%", s.MapRecordingProgress * 100)
                    : "コースの形を記録します。\nピットを出てコントロールラインを通過すると、1周分を記録してマップを表示します。";
                return;
            }

            _message.Visibility = Visibility.Collapsed;
            var size = new Size(ActualWidth, ActualHeight);
            if (size.Width < 10 || size.Height < 10) return;

            if (!ReferenceEquals(outline, _drawnOutline) || size != _drawnSize || mirror != _drawnMirror)
            {
                Fit(outline, size, mirror);
                var points = new PointCollection(outline.Select(p => ToScreen(p.X, p.Y, mirror)));
                if (points.Count > 0) points.Add(points[0]);
                _edge.Points = points;
                _surface.Points = points;
                PlaceStartLine(outline, mirror);
                _drawnOutline = outline;
                _drawnSize = size;
                _drawnMirror = mirror;
            }

            ClearDots();

            // Where the player would rejoin after a stop now: a dashed yellow ring.
            if (s.PitExitMarker is MapCar exit)
            {
                var p = ToScreen(exit.X, exit.Y, mirror);
                const double r = 26;
                var ring = new Ellipse
                {
                    Width = r,
                    Height = r,
                    Stroke = Theme.Own,
                    StrokeThickness = 2.5,
                    StrokeDashArray = new DoubleCollection { 2, 1.5 },
                    Fill = Theme.WithOpacity(Theme.Own, 0.12),
                };
                Canvas.SetLeft(ring, p.X - r / 2);
                Canvas.SetTop(ring, p.Y - r / 2);
                _canvas.Children.Add(ring);
                _dots.Add(ring);
            }

            foreach (var car in s.MapCars)
            {
                var pos = ToScreen(car.X, car.Y, mirror);
                var d = car.IsPlayer ? PlayerDotSize : car.SameClass ? DotSize : OtherClassDotSize;
                var fill = car.IsPlayer ? Theme.Own : Theme.ClassBrush(car.ClassColor);
                var dot = new Ellipse
                {
                    Width = d,
                    Height = d,
                    Fill = fill,
                    Opacity = car.IsPlayer || car.SameClass ? 1 : 0.75,
                    Stroke = car.IsPlayer ? Brushes.White : car.InPitLane ? Theme.Pit : Theme.Panel,
                    StrokeThickness = car.IsPlayer || car.InPitLane ? 3 : 2.5,
                    Effect = car.IsPlayer ? PlayerGlow : null,
                };
                Canvas.SetLeft(dot, pos.X - d / 2);
                Canvas.SetTop(dot, pos.Y - d / 2);
                _canvas.Children.Add(dot);
                _dots.Add(dot);
            }
        }

        /// <summary>A short white line across the track at lap distance 0.</summary>
        private void PlaceStartLine(IReadOnlyList<MapPoint> outline, bool mirror)
        {
            var a = ToScreen(outline[0].X, outline[0].Y, mirror);
            var b = ToScreen(outline[2].X, outline[2].Y, mirror);
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            var len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-6)
            {
                _startLine.Visibility = Visibility.Collapsed;
                return;
            }

            // Perpendicular to the direction of travel, a bit wider than the track.
            var nx = -dy / len * 13;
            var ny = dx / len * 13;
            _startLine.X1 = a.X - nx;
            _startLine.Y1 = a.Y - ny;
            _startLine.X2 = a.X + nx;
            _startLine.Y2 = a.Y + ny;
            _startLine.Visibility = Visibility.Visible;
        }

        private void ClearDots()
        {
            foreach (var d in _dots) _canvas.Children.Remove(d);
            _dots.Clear();
        }

        private void Fit(IReadOnlyList<MapPoint> outline, Size size, bool mirror)
        {
            const double pad = 30;
            _minX = outline.Min(p => p.X);
            var maxX = outline.Max(p => p.X);
            var minY = outline.Min(p => p.Y);
            _maxY = outline.Max(p => p.Y);
            var w = Math.Max(maxX - _minX, 1e-6);
            var h = Math.Max(_maxY - minY, 1e-6);
            _scale = Math.Min((size.Width - 2 * pad) / w, (size.Height - 2 * pad) / h);
            _offX = (size.Width - w * _scale) / 2;
            _offY = (size.Height - h * _scale) / 2;
            if (mirror) _minX = maxX; // measured from the other side
        }

        private Point ToScreen(double x, double y, bool mirror)
        {
            var dx = mirror ? _minX - x : x - _minX;
            return new Point(_offX + dx * _scale, _offY + (_maxY - y) * _scale);
        }

        private static Effect CreateGlow()
        {
            var glow = new DropShadowEffect
            {
                Color = Color.FromRgb(0xFF, 0xD4, 0x00),
                BlurRadius = 18,
                ShadowDepth = 0,
                Opacity = 0.9,
            };
            glow.Freeze();
            return glow;
        }
    }
}
