using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Vj_S0le_0.Project;
using Slider = System.Windows.Controls.Slider;
using Brushes = System.Windows.Media.Brushes;

namespace Vj_S0le_0;

public partial class MainWindow
{
    private Expander WallCalibrationEditor(WallSettings wall, int index)
    {
        var editor = new Expander
        {
            Header = "Calibrar projeção", Foreground = WallBrush("Text"),
            BorderBrush = WallBrush("Hairline"), BorderThickness = new Thickness(0, 1, 0, 0),
            Background = Brushes.Transparent, Padding = new Thickness(0, 6, 0, 0), Margin = new Thickness(0, 10, 0, 0)
        };
        void Save(WallCalibration value)
        {
            wall.Calibrations ??= new();
            while (wall.Calibrations.Count <= index) wall.Calibrations.Add(new());
            wall.Calibrations[index] = value;
            _project?.MarkDirty("wall-calibration");
        }
        void Build()
        {
            var state = wall.Calibrations != null && index < wall.Calibrations.Count
                ? wall.Calibrations[index]?.Normalize() ?? new WallCalibration() : new WallCalibration();
            var panel = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            editor.Content = panel;
            panel.Children.Add(WallText("Ajuste os cantos e a suavização das bordas desta área.", 12, WallBrush("Faint")));
            var syncing = false;
            void SliderRow(string label, double min, double max, double value,
                Func<double, WallCalibration> change, Func<WallCalibration, double> read)
            {
                var title = WallText($"{label} · {value:P0}", 12, WallBrush("Muted"), false, 2);
                var slider = new Slider
                {
                    Style = (Style)FindResource("ThinSlider"),
                    Minimum = min, Maximum = max, Value = value, TickFrequency = .01,
                    Margin = new Thickness(0, 0, 0, 6)
                };
                panel.Children.Add(title); panel.Children.Add(slider);
                slider.ValueChanged += (_, _) =>
                {
                    if (syncing) return;
                    state = change(slider.Value);
                    var actual = read(state);
                    if (Math.Abs(actual - slider.Value) > .00001)
                    {
                        syncing = true; slider.Value = actual; syncing = false;
                    }
                    title.Text = $"{label} · {actual:P0}";
                    Save(state);
                };
            }
            static WallPoint Corner(WallCalibration c, int n) => n switch
                { 0 => c.TopLeft, 1 => c.TopRight, 2 => c.BottomRight, _ => c.BottomLeft };
            var corners = new[] { "Superior esquerdo", "Superior direito", "Inferior direito", "Inferior esquerdo" };
            for (var i = 0; i < 4; i++)
            {
                var n = i; var pt = Corner(state, n);
                var left = n is 0 or 3; var top = n is 0 or 1;
                SliderRow(corners[n] + " · X", left ? 0 : .51, left ? .49 : 1, pt.X,
                    v => state.WithCorner(n, true, v), c => Corner(c, n).X);
                SliderRow(corners[n] + " · Y", top ? 0 : .51, top ? .49 : 1, pt.Y,
                    v => state.WithCorner(n, false, v), c => Corner(c, n).Y);
            }
            var edges = new[] { "Borda esquerda", "Borda direita", "Borda superior", "Borda inferior" };
            static double Fade(WallCalibration c, int n) => n switch
                { 0 => c.FadeLeft, 1 => c.FadeRight, 2 => c.FadeTop, _ => c.FadeBottom };
            for (var i = 0; i < 4; i++)
            {
                var n = i;
                SliderRow(edges[n] + " · transição", 0, .45, Fade(state, n),
                    v => state.WithFade(n, v), c => Fade(c, n));
            }
            panel.Children.Add(WallText("Recorte da imagem · ajuste para alinhar áreas sobrepostas.", 12, WallBrush("Faint")));
            static double Crop(WallCalibration c, int n) => n switch
                { 0 => c.CropLeft, 1 => c.CropRight, 2 => c.CropTop, _ => c.CropBottom };
            for (var i = 0; i < 4; i++)
            {
                var n = i;
                SliderRow(edges[n] + " · recorte", 0, .45, Crop(state, n),
                    v => state.WithCrop(n, v), c => Crop(c, n));
            }
            var reset = WallAction("Restaurar calibração", () => { Save(new()); Build(); }, toolTip: "Volta cantos, bordas e recortes desta área ao padrão");
            panel.Children.Add(reset);
        }
        editor.Expanded += (_, _) => { if (editor.Content == null) Build(); };
        return editor;
    }
}
