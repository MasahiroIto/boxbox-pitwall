using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using BoxBox.Core;
using BoxBox.Core.Map;

namespace BoxBox.Plugin.UI
{
    /// <summary>
    /// Track outline with a dot per car. The outline is redrawn only when it or the size changes;
    /// the dots move on every refresh. Map coordinates are Y-up, the screen is Y-down.
    /// </summary>
    internal sealed class TrackMapView : Grid
    {
        private const double DotSize = 14;
        private const double PlayerDotSize = 20;

        private readonly Canvas _canvas = new Canvas { ClipToBounds = true };
        private readonly Polyline _outline = new Polyline
        {
            Stroke = Theme.Rule,
            StrokeThickness = 8,
            StrokeLineJoin = PenLineJoin.Round,
        };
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

        private IReadOnlyList<MapPoint>? _drawnOutline;
        private Size _drawnSize;
        private bool _drawnMirror;
        private double _scale = 1, _offX, _offY, _minX, _maxY;

        public TrackMapView()
        {
            _canvas.Children.Add(_outline);
            Children.Add(_canvas);
            Children.Add(_message);
        }

        public void Update(PitwallState s, bool mirror)
        {
            var outline = s.TrackOutline;
            if (outline.Count == 0)
            {
                _outline.Points = new PointCollection();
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
                _outline.Points = points;
                _drawnOutline = outline;
                _drawnSize = size;
                _drawnMirror = mirror;
            }

            ClearDots();
            foreach (var car in s.MapCars)
            {
                var pos = ToScreen(car.X, car.Y, mirror);
                var d = car.IsPlayer ? PlayerDotSize : DotSize;
                var fill = car.IsPlayer ? Theme.Own
                    : car.InPitLane ? Theme.Pit
                    : car.SameClass ? Theme.Text
                    : Theme.Dim;
                var dot = new Ellipse
                {
                    Width = d,
                    Height = d,
                    Fill = fill,
                    Stroke = Theme.Background,
                    StrokeThickness = 2,
                };
                Canvas.SetLeft(dot, pos.X - d / 2);
                Canvas.SetTop(dot, pos.Y - d / 2);
                _canvas.Children.Add(dot);
                _dots.Add(dot);
            }
        }

        private void ClearDots()
        {
            foreach (var d in _dots) _canvas.Children.Remove(d);
            _dots.Clear();
        }

        private void Fit(IReadOnlyList<MapPoint> outline, Size size, bool mirror)
        {
            const double pad = 24;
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
    }
}
