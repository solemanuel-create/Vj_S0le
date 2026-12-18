using System;
using System.Windows;
using System.Windows.Controls;
using ListBox = System.Windows.Controls.ListBox;
using Image = System.Windows.Controls.Image;
using Color = System.Windows.Media.Color;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vj_S0le_0.Generative;

namespace Vj_S0le_0;

internal sealed class EffectBrowserWindow : Window
{
    private readonly ListBox _list = new();
    private readonly Image _image = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock _description = new() { TextWrapping = TextWrapping.Wrap, FontSize = 14 };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    public event Action<string?>? PreviewChanged;
    public event Action<string>? Applied;

    public EffectBrowserWindow(string? initial)
    {
        Title = "Biblioteca de efeitos";
        Width = 620;
        Height = 390;
        MinWidth = 470;
        MinHeight = 300;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(24, 30, 40));
        Foreground = Brushes.White;
        var grid = new Grid { Margin = new Thickness(14) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(175) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Content = grid;
        _list.Background = new SolidColorBrush(Color.FromRgb(36, 44, 56));
        _list.Foreground = Brushes.White;
        _list.Margin = new Thickness(0, 0, 12, 0);
        grid.Children.Add(_list);
        string? category = null;
        foreach (var effect in LayerEffectCatalog.Effects)
        {
            if (category != effect.Category)
            {
                category = effect.Category;
                _list.Items.Add(new ListBoxItem { Content = category, IsEnabled = false, FontWeight = FontWeights.Bold });
            }
            _list.Items.Add(new ListBoxItem { Content = LayerEffectCatalog.DisplayName(effect.Mode), Tag = effect });
        }
        var panel = new DockPanel();
        Grid.SetColumn(panel, 1);
        grid.Children.Add(panel);
        var apply = new Button { Content = "Aplicar à camada", Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(apply, Dock.Bottom);
        panel.Children.Add(apply);
        DockPanel.SetDock(_status, Dock.Bottom);
        panel.Children.Add(_status);
        DockPanel.SetDock(_description, Dock.Top);
        panel.Children.Add(_description);
        var frame = new Border { Background = Brushes.Black, Margin = new Thickness(0, 8, 0, 8), Child = _image };
        panel.Children.Add(frame);
        _list.SelectionChanged += (_, _) =>
        {
            _image.Source = null;
            if (_list.SelectedItem is not ListBoxItem { Tag: LayerEffectCatalog.Effect effect }) return;
            var global = GenerativeModule.ModeRequiresFeedback(effect.Mode);
            _description.Text = effect.Description;
            _status.Text = global ? "Feedback disponível apenas no FX global." : "Prévia generativa ao vivo. A camada permanece intacta até aplicar.";
            apply.IsEnabled = !global;
            PreviewChanged?.Invoke(global ? null : effect.Mode);
        };
        apply.Click += (_, _) =>
        {
            if (_list.SelectedItem is ListBoxItem { Tag: LayerEffectCatalog.Effect effect }
                && !GenerativeModule.ModeRequiresFeedback(effect.Mode))
            {
                Applied?.Invoke(effect.Mode);
                Close();
            }
        };
        Closed += (_, _) => PreviewChanged?.Invoke(null);
        foreach (ListBoxItem item in _list.Items)
            if (item.Tag is LayerEffectCatalog.Effect effect && effect.Mode == initial) { _list.SelectedItem = item; break; }
        if (_list.SelectedItem == null)
            foreach (ListBoxItem item in _list.Items)
                if (item.Tag is LayerEffectCatalog.Effect effect && !GenerativeModule.ModeRequiresFeedback(effect.Mode))
                { _list.SelectedItem = item; break; }
    }

    public string? SelectedMode => (_list.SelectedItem as ListBoxItem)?.Tag is LayerEffectCatalog.Effect effect
        && !GenerativeModule.ModeRequiresFeedback(effect.Mode) ? effect.Mode : null;

    public void ShowFrame(byte[] pixels, int width, int height)
    {
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bitmap.Freeze();
        _image.Source = bitmap;
    }
}
