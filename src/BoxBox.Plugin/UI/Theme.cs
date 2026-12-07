using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox.Plugin.UI
{
    /// <summary>
    /// Colours and text styles: a dark broadcast-timing look with panels on a deep blue-black,
    /// a red brand accent, yellow for the player and the usual timing colours (purple best, green PB).
    /// </summary>
    internal static class Theme
    {
        // Surfaces, from the back to the front.
        public static readonly Brush Background = Hex("#06080C");
        public static readonly Brush Window = Gradient("#0B1018", "#05070A", vertical: true);
        public static readonly Brush Panel = Hex("#0D121A");
        public static readonly Brush PanelHi = Hex("#151C27");
        public static readonly Brush RowAlt = Hex("#0A0F16");
        public static readonly Brush Rule = Hex("#1D2634");
        public static readonly Brush RowRule = Hex("#121924");

        // Text.
        public static readonly Brush Text = Hex("#EEF2F7");
        public static readonly Brush Dim = Hex("#8692A6");
        public static readonly Brush Faint = Hex("#4C576A");

        // Accents.
        public static readonly Brush Brand = Gradient("#FF2D46", "#C8102E", vertical: false);
        public static readonly Brush BrandSolid = Hex("#FF2D46");
        public static readonly Brush Own = Hex("#FFD400");
        public static readonly Brush OwnRow = Gradient("#55FFD400", "#08FFD400", vertical: false);
        public static readonly Brush OverallBest = Hex("#C084FF");
        public static readonly Brush OverallBestBack = Hex("#33A855F7");
        public static readonly Brush PersonalBest = Hex("#2FE07A");
        public static readonly Brush Closing = Hex("#4FA3FF");
        public static readonly Brush Opening = Hex("#FF8A3D");
        public static readonly Brush Pit = Hex("#22D3EE");
        public static readonly Brush PitRow = Gradient("#4022D3EE", "#0522D3EE", vertical: false);
        public static readonly Brush Wet = Hex("#3B8BFF");
        public static readonly Brush Good = Hex("#2FE07A");
        public static readonly Brush Warning = Hex("#FFB020");
        public static readonly Brush Danger = Hex("#FF3B3B");

        // Track map.
        public static readonly Brush TrackEdge = Hex("#1A2331");
        public static readonly Brush TrackSurface = Hex("#3A475B");

        // Flags.
        public static readonly Brush FlagGreen = Hex("#1DB954");
        public static readonly Brush FlagYellow = Hex("#FFD400");
        public static readonly Brush FlagBlue = Hex("#2F6BFF");
        public static readonly Brush FlagWhite = Hex("#F2F2F2");
        public static readonly Brush FlagRed = Hex("#E5302A");
        public static readonly Brush FlagBlack = Hex("#000000");

        // Fonts that ship with Windows 10/11, so nothing has to be installed.
        public static readonly FontFamily Numbers = new FontFamily("Bahnschrift, Yu Gothic UI");
        public static readonly FontFamily Labels = new FontFamily("Bahnschrift SemiCondensed, Bahnschrift, Yu Gothic UI");
        public static readonly FontFamily Body = new FontFamily("Yu Gothic UI, Segoe UI");

        public static TextBlock Label(string text, double size = 13) => new TextBlock
        {
            Text = text.ToUpperInvariant(),
            FontFamily = Labels,
            FontWeight = FontWeights.SemiBold,
            FontSize = size,
            Foreground = Dim,
            VerticalAlignment = VerticalAlignment.Center,
        };

        public static TextBlock Number(string text, double size, Brush? color = null, TextAlignment align = TextAlignment.Left) => new TextBlock
        {
            Text = text,
            FontFamily = Numbers,
            FontWeight = FontWeights.SemiBold,
            FontSize = size,
            Foreground = color ?? Text,
            TextAlignment = align,
            VerticalAlignment = VerticalAlignment.Center,
        };

        private static readonly Dictionary<string, Brush> ClassBrushes = new Dictionary<string, Brush>();

        /// <summary>
        /// Brush for a class colour as sims give it: "#FFDA59", "#FFFFDA59" or "0xffda59".
        /// Falls back to the dim text colour.
        /// </summary>
        public static Brush ClassBrush(string? color)
        {
            if (string.IsNullOrWhiteSpace(color)) return Dim;
            if (ClassBrushes.TryGetValue(color!, out var cached)) return cached;

            Brush brush = Dim;
            var hex = color!.Trim();
            if (hex.StartsWith("0x", System.StringComparison.OrdinalIgnoreCase)) hex = hex.Substring(2);
            if (hex.StartsWith("#")) hex = hex.Substring(1);
            if ((hex.Length == 6 || hex.Length == 8) && uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
            {
                var c = hex.Length == 6
                    ? Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v)
                    : Color.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
                if (c.A == 0) c.A = 255;
                // Pure black or near-black classes would vanish on the dark background.
                if (c.R + c.G + c.B < 90) c = Color.FromRgb(0x86, 0x92, 0xA6);
                var b = new SolidColorBrush(c);
                b.Freeze();
                brush = b;
            }

            ClassBrushes[color!] = brush;
            return brush;
        }

        public static Brush WithOpacity(Brush brush, double opacity)
        {
            var b = brush.Clone();
            b.Opacity = opacity;
            b.Freeze();
            return b;
        }

        private static Brush Hex(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        private static Brush Gradient(string from, string to, bool vertical)
        {
            var brush = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString(from),
                (Color)ColorConverter.ConvertFromString(to),
                vertical ? new Point(0, 0) : new Point(0, 0.5),
                vertical ? new Point(0, 1) : new Point(1, 0.5));
            brush.Freeze();
            return brush;
        }
    }
}
