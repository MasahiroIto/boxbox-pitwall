using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace BoxBox.Plugin.UI
{
    /// <summary>BoxBox page inside SimHub: pick the monitor and open the pitwall window.</summary>
    internal sealed class SettingsControl : UserControl
    {
        public SettingsControl(BoxBoxPlugin plugin)
        {
            var panel = new StackPanel { Margin = new Thickness(16) };

            panel.Children.Add(new TextBlock
            {
                Text = "BoxBox ピットウォール",
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 12),
            });

            panel.Children.Add(new TextBlock { Text = "表示するモニター", Margin = new Thickness(0, 0, 0, 4) });
            var monitors = new ComboBox { Width = 320, HorizontalAlignment = HorizontalAlignment.Left };
            var screens = System.Windows.Forms.Screen.AllScreens;
            for (var i = 0; i < screens.Length; i++)
            {
                var b = screens[i].Bounds;
                monitors.Items.Add(string.Format(CultureInfo.InvariantCulture, "{0}: {1}×{2}{3}",
                    i + 1, b.Width, b.Height, screens[i].Primary ? "(メイン)" : ""));
            }

            monitors.SelectedIndex = screens.Length == 0 ? -1 : System.Math.Min(plugin.Settings.MonitorIndex, screens.Length - 1);
            monitors.SelectionChanged += (s, e) =>
            {
                if (monitors.SelectedIndex < 0) return;
                plugin.Settings.MonitorIndex = monitors.SelectedIndex;
                plugin.SaveSettings();
            };
            panel.Children.Add(monitors);

            var openOnStart = new CheckBox
            {
                Content = "SimHub の起動時に開く",
                IsChecked = plugin.Settings.OpenOnStart,
                Margin = new Thickness(0, 12, 0, 0),
            };
            openOnStart.Click += (s, e) =>
            {
                plugin.Settings.OpenOnStart = openOnStart.IsChecked == true;
                plugin.SaveSettings();
            };
            panel.Children.Add(openOnStart);

            var mirror = new CheckBox
            {
                Content = "コースマップを左右反転する(実際のコースと鏡写しに見えるとき)",
                IsChecked = plugin.Settings.MirrorMap,
                Margin = new Thickness(0, 8, 0, 0),
            };
            mirror.Click += (s, e) =>
            {
                plugin.Settings.MirrorMap = mirror.IsChecked == true;
                plugin.SaveSettings();
            };
            panel.Children.Add(mirror);

            // Pit loss for the pit exit prediction, until BoxBox has measured one of your stops.
            var lossRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            lossRow.Children.Add(new TextBlock { Text = "ピットロス(秒)の初期値", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            var loss = new TextBox { Width = 70, Text = plugin.Settings.PitLossSec.ToString("0.#", CultureInfo.InvariantCulture) };
            loss.LostFocus += (s, e) =>
            {
                if (double.TryParse(loss.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0 && v < 600)
                {
                    plugin.Settings.PitLossSec = v;
                    plugin.SaveSettings();
                }

                loss.Text = plugin.Settings.PitLossSec.ToString("0.#", CultureInfo.InvariantCulture);
            };
            lossRow.Children.Add(loss);
            lossRow.Children.Add(new TextBlock
            {
                Text = "まだ測っていないコースで使う値です。自分がピットに入るとロスを測ってコースごとに保存し、次からはその値を使います。",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0),
            });
            panel.Children.Add(lossRow);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 0) };
            var open = new Button { Content = "ピットウォールを開く", Padding = new Thickness(16, 6, 16, 6) };
            open.Click += (s, e) => plugin.OpenWindow();
            var close = new Button { Content = "閉じる", Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(8, 0, 0, 0) };
            close.Click += (s, e) => plugin.CloseWindow();
            buttons.Children.Add(open);
            buttons.Children.Add(close);
            panel.Children.Add(buttons);

            panel.Children.Add(new TextBlock
            {
                Text = "ピットウォール画面は Esc キーでも閉じられます。燃費の平均に使う周回数などは、今後この画面に追加します。",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 16, 0, 0),
                MaxWidth = 520,
                HorizontalAlignment = HorizontalAlignment.Left,
            });

            Content = panel;
        }
    }
}
