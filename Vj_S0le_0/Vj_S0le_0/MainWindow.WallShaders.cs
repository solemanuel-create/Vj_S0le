using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using TextBlock = System.Windows.Controls.TextBlock;
using Brushes = System.Windows.Media.Brushes;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

public partial class MainWindow
{
    private Window? _wallShaderWindow;
    private Button? _wallShaderModeButton;
    private TextBlock? _wallShaderStatus;

    private void SetWallShaderMosaic(bool enabled)
    {
        if (_project == null) return;
        var w = _project.Current.Wall;
        if (enabled)
        {
            w.Enabled = true;
            w.Quadrants = true;
            w.ConsoleScreen = -1;
            w.Mirror = true;
            if (_programOutWindow == null)
            {
                var screens = System.Windows.Forms.Screen.AllScreens;
                var secondary = Array.FindIndex(screens, screen => !screen.Primary);
                if (secondary >= 0)
                {
                    var po = _project.Current.ProgramOut;
                    po.Enabled = true;
                    OpenProgramOut(secondary, po.Width, po.Height);
                    _wallShaderOpenedOutput = _programOutWindow != null;
                }
            }
        }
        else
        {
            w.Enabled = false;
            w.Quadrants = false;
            if (_wallShaderOpenedOutput) { CloseProgramOut(); _wallShaderOpenedOutput = false; }
        }
        _project.MarkDirty("wall-quadrants");
        _wallPanelSig = "";
        RefreshWallPanel();
        RefreshWallShaderStatus();
    }

    private void RefreshWallShaderStatus()
    {
        if (_project == null || _wallShaderModeButton == null || _wallShaderStatus == null) return;
        var active = _project.Current.Wall.Enabled && _project.Current.Wall.Quadrants;
        _wallShaderModeButton.Content = active ? "Desativar mosaico 2×2" : "Ativar mosaico 2×2";
        _wallShaderStatus.Text = active
            ? (_programOutWindow != null ? "Mosaico ativo · saída externa ligada" : "Mosaico ativo · prévia local")
            : "Mosaico desligado · ative para enviar os quatro efeitos";
    }

    private void WallShaders_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        if (_wallShaderWindow != null) { _wallShaderWindow.Activate(); return; }
        var win = new Window
        {
            Owner = this, Title = "Shaders por tela · Mosaico 2×2", Width = 610, Height = 480,
            MinWidth = 490, MinHeight = 400, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.FromRgb(24, 29, 35)), Foreground = Brushes.White
        };
        _wallShaderWindow = win;
        var root = new StackPanel { Margin = new Thickness(20) };
        win.Content = root;
        root.Children.Add(new TextBlock { Text = "Shaders por tela", FontSize = 23, FontWeight = FontWeights.SemiBold });
        root.Children.Add(new TextBlock
        {
            Text = "Cada área recebe um shader independente. As escolhas são aplicadas ao vivo e salvas com o projeto.",
            FontSize = 14, Foreground = Brushes.LightGray, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 5, 0, 14)
        });
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition());
        grid.RowDefinitions.Add(new RowDefinition());
        root.Children.Add(grid);
        var names = new[] { "Superior esquerda", "Superior direita", "Inferior esquerda", "Inferior direita" };
        var wall = _project.Current.Wall;
        wall.Shaders ??= new List<string>();
        while (wall.Shaders.Count < 4) wall.Shaders.Add("");
        for (var i = 0; i < 4; i++)
        {
            var index = i;
            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(38, 45, 53)),
                CornerRadius = new CornerRadius(6), Padding = new Thickness(12), Margin = new Thickness(0, 0, 8, 8)
            };
            Grid.SetColumn(card, i % 2); Grid.SetRow(card, i / 2);
            grid.Children.Add(card);
            var stack = new StackPanel(); card.Child = stack;
            stack.Children.Add(new TextBlock
            {
                Text = $"Tela {i + 1} · {names[i]}", FontSize = 15, FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.Gold, Margin = new Thickness(0, 0, 0, 8)
            });
            var choices = new List<(string File, string Label)> { ("", "Herdar shader global"), (WallSettings.NoShader, "Sem shader") };
            if (_shader != null) choices.AddRange(_shader.Entries.Select(e => (e.FileName, e.FileName)));
            var selected = wall.Shaders[index] ?? "";
            if (!choices.Any(c => string.Equals(c.File, selected, StringComparison.OrdinalIgnoreCase)))
                choices.Add((selected, "Ausente: " + selected));
            var combo = new ComboBox { FontSize = 14, MinHeight = 30, Foreground = Brushes.Black, Background = Brushes.White };
            foreach (var choice in choices) combo.Items.Add(choice.Label);
            combo.SelectedIndex = choices.FindIndex(c => string.Equals(c.File, selected, StringComparison.OrdinalIgnoreCase));
            combo.SelectionChanged += (_, _) =>
            {
                if (_project == null || combo.SelectedIndex < 0) return;
                var current = _project.Current.Wall;
                current.Shaders ??= new List<string>();
                while (current.Shaders.Count < 4) current.Shaders.Add("");
                current.Shaders[index] = choices[combo.SelectedIndex].File;
                _project.MarkDirty("wall-shader");
                _wallPanelSig = "";
            };
            stack.Children.Add(combo);
        }
        _wallShaderStatus = new TextBlock { FontSize = 13, Foreground = Brushes.LightGray, Margin = new Thickness(0, 8, 0, 10) };
        root.Children.Add(_wallShaderStatus);
        var actions = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        root.Children.Add(actions);
        _wallShaderModeButton = new Button { Padding = new Thickness(12, 7, 12, 7), FontSize = 14, Margin = new Thickness(0, 0, 8, 0) };
        _wallShaderModeButton.Click += (_, _) =>
        {
            var current = _project!.Current.Wall;
            SetWallShaderMosaic(!(current.Enabled && current.Quadrants));
        };
        actions.Children.Add(_wallShaderModeButton);
        var close = new Button { Content = "Fechar painel", Padding = new Thickness(12, 7, 12, 7), FontSize = 14 };
        close.Click += (_, _) => win.Close(); actions.Children.Add(close);
        win.Activated += (_, _) => RefreshWallShaderStatus();
        win.Closed += (_, _) => { _wallShaderWindow = null; _wallShaderModeButton = null; _wallShaderStatus = null; };
        RefreshWallShaderStatus();
        win.Show();
    }
}
