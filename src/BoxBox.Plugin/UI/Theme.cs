using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoxBox.Plugin.UI
{
    /// <summary>Colours and text styles from the screen design (black timing-monitor look).</summary>
    internal static class Theme
    {
        public static readonly Brush Background = Hex("#050505");
        public static readonly Brush Rule = Hex("#262626");
        public static readonly Brush RowRule = Hex("#1A1A1A");
        public static readonly Brush Text = Hex("#EDEDED");
        public static readonly Brush Dim = Hex("#8C8C8C");
        public static readonly Brush Own = Hex("#FFD400");
        public static readonly Brush OverallBest = Hex("#B57BFF");
        public static readonly Brush PersonalBest = Hex("#1DB954");
        public static readonly Brush Closing = Hex("#4FA3FF");
        public static readonly Brush Opening = Hex("#FF8A3D");
        public static readonly Brush Pit = Hex("#22D3EE");
        public static readonly Brush PitRow = Hex("#0B2A2E");
        public static readonly Brush Wet = Hex("#4FA3FF");

        // Flags.
        public static readonly Brush FlagGreen = Hex("#1DB954");
        public static readonly Brush FlagYellow = Hex("#FFD400");
        public static readonly Brush FlagBlue = Hex("#2F6BFF");
        public static readonly Brush FlagWhite = Hex("#F2F2F2");
        public static readonly Brush FlagRed = Hex("#E5302A");
        public static readonly Brush FlagBlack = Hex("#000000");
        public static readonly Brush Warning = Hex("#FF8A3D");

        // Fonts that ship with Windows 10/11, so nothing has to be installed.
        public static readonly FontFamily Numbers = new FontFamily("Bahnschrift, Yu Gothic UI");
        public static readonly FontFamily Labels = new FontFamily("Bahnschrift SemiCondensed, Bahnschrift, Yu Gothic UI");
        public static readonly FontFamily Body = new FontFamily("Yu Gothic UI, Segoe UI");

        public static TextBlock Label(string text, double size = 15) => new TextBlock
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

        private static Brush Hex(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }
    }
}
