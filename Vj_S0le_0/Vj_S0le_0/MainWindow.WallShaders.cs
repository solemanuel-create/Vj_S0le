using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using TextBlock = System.Windows.Controls.TextBlock;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;
using Vj_S0le_0.Project;
using Vj_S0le_0.Media;

namespace Vj_S0le_0;

public partial class MainWindow
{
    private Window? _wallShaderWindow;
    private StackPanel? _wallPanelRoot;
    private string[] _wallCameras = Array.Empty<string>();
    private bool _wallIdentify;
    private int _wallTarget = -1;
    private readonly Dictionary<int, TextBlock> _wallSourceLabels = new();
    private System.Windows.Threading.DispatcherTimer? _wallStatusTimer;
    private sealed record WallSourceLease(IMediaSource Source, bool Owned);
    private readonly Dictionary<string, WallSourceLease> _wallSources = new(StringComparer.OrdinalIgnoreCase);

    private void SyncWallSources(WallSettings? wall)
    {
        if (_media == null || _project == null) return;
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (wall?.Sources != null)
            for (var i = 0; i < Math.Min(4, wall.Sources.Count); i++)
            {
                if (wall.CellEnabled != null && i < wall.CellEnabled.Count && !wall.CellEnabled[i]) continue;
                if (wall.SoloCell >= 0 && wall.SoloCell != i) continue;
                var uri = wall.Sources[i];
                if (!string.IsNullOrWhiteSpace(uri) && uri != WallSettings.EmptySource) wanted.Add(uri);
            }
        foreach (var uri in _wallSources.Keys.Where(k => !wanted.Contains(k)).ToArray())
        {
            var lease = _wallSources[uri];
            _wallSources.Remove(uri);
            // Scene layers can acquire a source while it is used by the wall.
            var inScene = _project.Current.Scenes.Any(s => s.Layers.Any(l =>
                string.Equals(l.MediaUri, uri, StringComparison.OrdinalIgnoreCase)));
            if (lease.Owned && !inScene && !string.Equals(_webcamUri, uri, StringComparison.OrdinalIgnoreCase))
                _media.Release(uri);
        }
        foreach (var uri in wanted)
        {
            if (_wallSources.ContainsKey(uri)) continue;
            try
            {
                var key = uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)
                    ? uri : ProjectStore.ResolveMediaPath(uri);
                var exists = _media.Sources.TryGetValue(key, out var existing);
                var source = existing ?? _media.Resolve(uri);
                _wallSources[uri] = new WallSourceLease(source, !exists);
            }
            catch (Exception ex) { _logger?.Warn("[Wall] Source: " + ex.Message); }
        }
    }

    private int DefaultWallTarget()
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        var saved = _project?.Current.ProgramOut;
        if (saved?.ScreenDevice is { Length: > 0 } device)
        {
            var found = Array.FindIndex(screens, s => string.Equals(s.DeviceName, device, StringComparison.OrdinalIgnoreCase));
            if (found >= 0) return found;
        }
        var secondary = Array.FindIndex(screens, s => !s.Primary);
        return secondary;
    }

    // The splitter receives one Windows output. Its four areas are controlled
    // independently in the composition and cannot power off physical displays.
    private void ApplyWallPresentation(bool mosaic, bool external, int target)
    {
        if (_project == null || _render == null) return;
        var wall = _project.Current.Wall;
        if (_output?.WallActive == true) _output.SetWall(Array.Empty<int>());
        wall.Enabled = mosaic;
        wall.Quadrants = mosaic;
        wall.ConsoleScreen = -1;
        if (mosaic) wall.Mirror = true;
        if (!mosaic) _wallIdentify = false;
        _render.WallIdentify = _wallIdentify;
        var screens = System.Windows.Forms.Screen.AllScreens;
        if (external && target >= 0 && target < screens.Length)
        {
            var po = _project.Current.ProgramOut;
            po.Enabled = true;
            OpenProgramOut(target, po.Width, po.Height);
        }
        else if (_programOutWindow != null) CloseProgramOut();
        RefreshGoLiveBtn();
        _project.MarkDirty("wall-presentation");
        _wallPanelSig = "";
        RefreshWallPanel();
        RefreshUnifiedWallPanel();
    }

    private async void WallShaders_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        if (_wallShaderWindow != null) { _wallShaderWindow.Activate(); return; }
        _wallTarget = DefaultWallTarget();
        var win = new Window
        {
            Owner = this, Title = "Video Wall · Saída e telas", Width = 800, Height = 760,
            MinWidth = 560, MinHeight = 440, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = WallBrush("Bg"), Foreground = WallBrush("Text"),
            FontFamily = FontFamily, FontSize = 13, UseLayoutRounding = true
        };
        ApplyWallWindowTheme(win);
        _wallShaderWindow = win;
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _wallPanelRoot = new StackPanel { Margin = new Thickness(18) };
        scroll.Content = _wallPanelRoot; win.Content = scroll;
        win.Closed += (_, _) =>
        {
            _wallShaderWindow = null; _wallPanelRoot = null;
            _wallIdentify = false;
            _wallStatusTimer?.Stop(); _wallStatusTimer = null;
            _wallSourceLabels.Clear();
            if (_render != null) _render.WallIdentify = false;
        };
        win.Activated += (_, _) => RefreshUnifiedWallPanel();
        RefreshUnifiedWallPanel();
        win.Show();
        _wallStatusTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _wallStatusTimer.Tick += (_, _) => UpdateWallSourceLabels();
        _wallStatusTimer.Start();
        try
        {
            _wallCameras = await WebcamMediaSource.ListDevicesAsync();
            RefreshUnifiedWallPanel();
        }
        catch (Exception ex) { _logger?.Warn("[Wall] Camera list: " + ex.Message); }
    }

    /// <summary>Janela própria não herda o dicionário da MainWindow: copia os
    /// brushes e os templates implícitos de ComboBox para manter a mesma
    /// linguagem visual escura/minimalista do console.</summary>
    private void ApplyWallWindowTheme(Window win)
    {
        foreach (var key in new[] { "Bg", "Panel", "Raised", "Hairline", "Text", "Muted", "Faint", "Acc", "AccDim", "Green", "Mag", "Red", "Amber" })
        {
            if (TryFindResource(key) is Brush brush) win.Resources[key] = brush;
        }
        foreach (var t in new[] { typeof(ComboBox), typeof(ComboBoxItem) })
        {
            if (TryFindResource(t) is Style style) win.Resources[t] = style;
        }
    }

    private Brush WallBrush(string key) => TryFindResource(key) as Brush ?? Brushes.White;

    private static TextBlock WallText(string text, double size, Brush color, bool bold = false, double marginBottom = 5)
        => new() { Text = text, FontSize = size, Foreground = color, TextWrapping = TextWrapping.Wrap,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new Thickness(0, 0, 0, marginBottom) };

    private TextBlock WallSection(string text)
        => new() { Text = text, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = WallBrush("Text"), Margin = new Thickness(0, 4, 0, 4) };

    private TextBlock WallFieldLabel(string text)
        => new() { Text = text, FontSize = 12, Foreground = WallBrush("Faint"), Margin = new Thickness(0, 4, 0, 2) };

    private Border WallChip(string name, string value, Brush accent)
    {
        var sp = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        sp.Children.Add(new TextBlock { Text = name, FontSize = 12, Foreground = WallBrush("Faint"), VerticalAlignment = VerticalAlignment.Center });
        sp.Children.Add(new TextBlock { Text = value, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = accent, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        return new Border
        {
            Background = WallBrush("Raised"), BorderBrush = WallBrush("Hairline"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3), Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(0, 0, 6, 6), Child = sp
        };
    }

    private Button WallAction(string text, Action action, bool primary = false, bool danger = false, string? toolTip = null)
    {
        var b = new Button
        {
            Content = text, Style = (Style)FindResource(primary ? "SegBtnOn" : "SegBtn"),
            FontSize = 13, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 6, 6),
            MinHeight = 30, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = toolTip
        };
        if (danger)
        {
            b.Background = (Brush)FindResource("Raised");
            b.Foreground = (Brush)FindResource("Red");
            b.BorderBrush = (Brush)FindResource("Red");
        }
        b.Click += (_, _) => action(); return b;
    }

    private void UpdateWallSourceLabels()
    {
        if (_project == null) return;
        var wall = _project.Current.Wall;
        var ready = WallBrush("Green");
        var warn = WallBrush("Amber");
        var err = WallBrush("Red");
        var faint = WallBrush("Faint");
        foreach (var (i, label) in _wallSourceLabels)
        {
            var uri = i < wall.Sources.Count ? wall.Sources[i] : "";
            string text;
            Brush color;
            if (string.IsNullOrEmpty(uri))
            { text = "Cena ativa do projeto"; color = faint; }
            else if (uri == WallSettings.EmptySource)
            { text = "Sem mídia"; color = faint; }
            else if (!wall.IsCellVisible(i))
            { text = "Área desligada"; color = faint; }
            else if (_wallSources.TryGetValue(uri, out var lease))
            {
                switch (lease.Source.State)
                {
                    case MediaSourceState.Ready: text = "Fonte pronta"; color = ready; break;
                    case MediaSourceState.Loading: text = "Abrindo fonte…"; color = warn; break;
                    case MediaSourceState.Faulted: text = "Falha na fonte · " + lease.Source.LastError; color = err; break;
                    case MediaSourceState.Missing: text = "Fonte indisponível"; color = err; break;
                    default: text = "Fonte parada"; color = warn; break;
                }
            }
            else { text = "Fonte aguardando ativação"; color = warn; }
            if (label.Text != text) label.Text = text;
            if (!ReferenceEquals(label.Foreground, color)) label.Foreground = color;
        }
    }

    private void RefreshUnifiedWallPanel()
    {
        if (_project == null || _wallPanelRoot == null) return;
        var root = _wallPanelRoot; root.Children.Clear(); _wallSourceLabels.Clear();
        var wall = _project.Current.Wall;
        var mosaic = wall.Enabled && wall.Quadrants;
        var external = _programOutWindow != null;
        var acc = WallBrush("Acc");
        var text = WallBrush("Text");
        var muted = WallBrush("Muted");
        var faint = WallBrush("Faint");
        var hairline = WallBrush("Hairline");
        var raised = WallBrush("Raised");
        var green = WallBrush("Green");

        root.Children.Add(new TextBlock { Text = "// VIDEO WALL 2×2", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = acc, Margin = new Thickness(0, 0, 0, 2) });
        root.Children.Add(new TextBlock { Text = "Video Wall", FontSize = 24, FontWeight = FontWeights.SemiBold, Foreground = text, Margin = new Thickness(0, 0, 0, 2) });
        root.Children.Add(WallText("Escolha a saída do Windows e depois o conteúdo de cada área do splitter.", 13, muted));

        var chips = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
        chips.Children.Add(WallChip("Mosaico 2×2", mosaic ? "ATIVO" : "DESLIGADO", mosaic ? green : faint));
        chips.Children.Add(WallChip("Saída externa", external ? "LIGADA" : "DESLIGADA", external ? green : faint));
        root.Children.Add(chips);
        root.Children.Add(new Border { Height = 1, Background = hairline, Margin = new Thickness(0, 8, 0, 12) });

        root.Children.Add(WallSection("Saída física do Windows"));
        var screens = System.Windows.Forms.Screen.AllScreens;
        var target = new ComboBox { FontSize = 13, MinHeight = 32, Margin = new Thickness(0, 0, 0, 4), MaxDropDownHeight = 220 };
        target.Items.Add("Sem saída externa · somente prévia");
        for (var i = 0; i < screens.Length; i++)
            target.Items.Add($"{screens[i].DeviceName} · {screens[i].Bounds.Width}×{screens[i].Bounds.Height}{(screens[i].Primary ? " · principal" : "")}");
        target.SelectedIndex = _wallTarget >= 0 && _wallTarget < screens.Length ? _wallTarget + 1 : 0;
        target.SelectionChanged += (_, _) =>
        {
            _wallTarget = target.SelectedIndex - 1;
            if (_wallTarget >= 0 && _wallTarget < screens.Length && _project != null)
            {
                var po = _project.Current.ProgramOut;
                po.Screen = _wallTarget;
                po.ScreenDevice = screens[_wallTarget].DeviceName;
                _project.MarkDirty("program-out-target");
            }
            if (_programOutWindow != null)
                ApplyWallPresentation(mosaic, _wallTarget >= 0, _wallTarget);
        };
        root.Children.Add(target);
        root.Children.Add(WallText("Escolher outra tela enquanto a saída está ligada move a saída para ela.", 12, faint));

        var actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 4) };
        root.Children.Add(actions);
        actions.Children.Add(WallAction(mosaic ? "Desativar 2×2" : "Ativar 2×2", () => ApplyWallPresentation(!mosaic, mosaic ? external : _wallTarget >= 0, _wallTarget), primary: !mosaic));
        actions.Children.Add(WallAction("Saída única", () => ApplyWallPresentation(false, _wallTarget >= 0, _wallTarget)));
        actions.Children.Add(WallAction("Desligar saída externa", () => ApplyWallPresentation(mosaic, false, _wallTarget), danger: external));
        if (mosaic)
            actions.Children.Add(WallAction(_wallIdentify ? "Parar identificação" : "Identificar áreas", () =>
            {
                _wallIdentify = !_wallIdentify;
                if (_render != null) _render.WallIdentify = _wallIdentify;
                RefreshUnifiedWallPanel();
            }, primary: _wallIdentify));
        if (mosaic && wall.SoloCell >= 0)
            actions.Children.Add(WallAction("Sair do solo", () => { wall.SoloCell = -1; _project.MarkDirty("wall-solo"); RefreshUnifiedWallPanel(); }, danger: true));
        root.Children.Add(WallText("No splitter, use Identificar áreas para descobrir a posição de cada tela. Desligar uma área a deixa preta. Solo mostra somente aquela área.", 12, faint));
        if (!mosaic)
        {
            var callout = new Border { Background = raised, BorderBrush = hairline, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 10, 0, 0) };
            callout.Child = WallText("Saída única envia a composição inteira à tela escolhida. Ative 2×2 para editar as quatro áreas.", 13, text, false, 0);
            root.Children.Add(callout);
            return;
        }
        wall.Shaders ??= new(); wall.Sources ??= new(); wall.CellEnabled ??= new();
        while (wall.Shaders.Count < 4) wall.Shaders.Add("");
        while (wall.Sources.Count < 4) wall.Sources.Add("");
        while (wall.CellEnabled.Count < 4) wall.CellEnabled.Add(true);
        var positions = new[] { "Superior esquerda", "Superior direita", "Inferior esquerda", "Inferior direita" };
        var grid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition()); grid.RowDefinitions.Add(new RowDefinition());
        root.Children.Add(grid);
        for (var i = 0; i < 4; i++)
        {
            var index = i;
            var card = new Border { Background = raised, BorderBrush = hairline, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(12), Margin = new Thickness(0, 0, 8, 8) };
            Grid.SetColumn(card, i % 2); Grid.SetRow(card, i / 2); grid.Children.Add(card);
            var stack = new StackPanel(); card.Child = stack;

            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var title = new TextBlock { Text = $"TELA {i + 1}", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = acc, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(title, Dock.Left);
            head.Children.Add(title);
            head.Children.Add(new TextBlock { Text = positions[i], FontSize = 12, Foreground = muted, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            stack.Children.Add(head);

            var toggles = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            stack.Children.Add(toggles);
            var cellOn = wall.CellEnabled[i];
            toggles.Children.Add(WallAction(cellOn ? "Ligada" : "Desligada", () =>
            {
                wall.CellEnabled[index] = !cellOn;
                _project.MarkDirty("wall-cell-enabled");
                RefreshUnifiedWallPanel();
            }, primary: cellOn, toolTip: "Liga ou desliga esta área do mosaico"));
            var soloOn = wall.SoloCell == i;
            toggles.Children.Add(WallAction(soloOn ? "Sair do solo" : "Solo", () =>
            {
                wall.SoloCell = wall.SoloCell == index ? -1 : index;
                if (wall.SoloCell >= 0) wall.CellEnabled[index] = true;
                _project.MarkDirty("wall-solo"); RefreshUnifiedWallPanel();
            }, primary: soloOn, toolTip: "Mostra somente esta área na saída"));

            stack.Children.Add(WallFieldLabel("Fonte de vídeo"));
            var sources = new List<(string Uri, string Label)> { ("", "Cena do projeto"), (WallSettings.EmptySource, "Sem mídia · só shader") };
            foreach (var camera in _wallCameras)
            {
                var colon = camera.IndexOf(':'); var name = colon >= 0 ? camera[(colon + 1)..] : camera;
                sources.Add(("webcam:" + name, "Câmera · " + name));
            }
            var source = wall.Sources[i] ?? "";
            if (!sources.Any(s => string.Equals(s.Uri, source, StringComparison.OrdinalIgnoreCase)))
                sources.Add((source, source.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) ? "Câmera · " + source[7..] : System.IO.Path.GetFileName(source)));
            var sc = new ComboBox { FontSize = 13, MinHeight = 30, Margin = new Thickness(0, 0, 0, 3), MaxDropDownHeight = 220 };
            foreach (var item in sources) sc.Items.Add(item.Label);
            sc.SelectedIndex = sources.FindIndex(s => string.Equals(s.Uri, source, StringComparison.OrdinalIgnoreCase));
            sc.SelectionChanged += (_, _) =>
            {
                if (sc.SelectedIndex < 0) return;
                wall.Sources[index] = sources[sc.SelectedIndex].Uri;
                if (wall.Sources[index].StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(wall.Shaders[index])) wall.Shaders[index] = WallSettings.NoShader;
                _project.MarkDirty("wall-source"); RefreshUnifiedWallPanel();
            };
            stack.Children.Add(sc);
            var status = new TextBlock { Text = "", FontSize = 12, Foreground = faint, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
            _wallSourceLabels[index] = status; stack.Children.Add(status);
            stack.Children.Add(WallAction("Escolher vídeo ou imagem…", () =>
            {
                var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Vídeo e imagem|*.mp4;*.mov;*.mkv;*.avi;*.webm;*.wmv;*.m4v;*.png;*.jpg;*.jpeg;*.bmp|Todos os arquivos|*.*" };
                if (dialog.ShowDialog(_wallShaderWindow) != true) return;
                wall.Sources[index] = ProjectStore.ToPortableMediaPath(dialog.FileName); _project.MarkDirty("wall-source"); RefreshUnifiedWallPanel();
            }, toolTip: "Seleciona um arquivo de vídeo ou imagem para esta área"));
            stack.Children.Add(WallFieldLabel("Shader"));
            var shaders = new List<(string File, string Label)> { ("", "Herdar shader global"), (WallSettings.NoShader, "Sem shader") };
            if (_shader != null) shaders.AddRange(_shader.Entries.Select(e => (e.FileName, e.FileName)));
            var shader = wall.Shaders[i] ?? "";
            if (!shaders.Any(s => string.Equals(s.File, shader, StringComparison.OrdinalIgnoreCase))) shaders.Add((shader, "Ausente · " + shader));
            var sh = new ComboBox { FontSize = 13, MinHeight = 30, Margin = new Thickness(0, 0, 0, 3), MaxDropDownHeight = 220 };
            foreach (var item in shaders) sh.Items.Add(item.Label);
            sh.SelectedIndex = shaders.FindIndex(s => string.Equals(s.File, shader, StringComparison.OrdinalIgnoreCase));
            sh.SelectionChanged += (_, _) =>
            {
                if (sh.SelectedIndex < 0) return;
                wall.Shaders[index] = shaders[sh.SelectedIndex].File; _project.MarkDirty("wall-shader");
            };
            stack.Children.Add(sh);
            stack.Children.Add(WallAction("Miniaturas de shaders…", () =>
                OpenShaderBrowser($"Tela {index + 1}", sh.SelectedIndex >= 0 ? shaders[sh.SelectedIndex].File : null, file =>
                {
                    var selectedIndex = shaders.FindIndex(s => string.Equals(s.File, file, StringComparison.OrdinalIgnoreCase));
                    if (selectedIndex >= 0) sh.SelectedIndex = selectedIndex;
                }), toolTip: "Abre a biblioteca visual de shaders"));
            stack.Children.Add(WallCalibrationEditor(wall, index));
        }
        UpdateWallSourceLabels();
        root.Children.Add(WallText("Para ver a câmera HD sem cobertura, escolha Sem shader. Shaders que usam vídeo podem combinar a câmera com o efeito. Câmera e Kinect podem disputar o mesmo USB.", 12, faint));
    }
}
