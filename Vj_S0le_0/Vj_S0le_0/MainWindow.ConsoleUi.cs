using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using Orientation = System.Windows.Controls.Orientation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vj_S0le_0.Project;
using Vj_S0le_0.Render;
using Vj_S0le_0.Scenes;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 9 — Console UI (mockup): chrome, painel // WALL, dual monitors,
/// frames prontos e overlay de layers (transform/quad/fit). Extraido de
/// MainWindow.xaml.cs sem mudanca de logica (partial class). Campos
/// _wallPanelSig/_monitorFrameW/_monitorFrameH migraram junto.
/// </summary>
public partial class MainWindow
{
    // ================= Console UI (mockup vj-console-ui) =================

    /// <summary>Último estado "enabled" observado por seção colapsável —
    /// a auto-expansão só dispara na transição off→on, nunca a cada refresh.
    /// Sem isso o usuário não conseguia recolher NENHUMA seção ligada:
    /// RefreshConsoleUi (~1 s) e o tick GL reabria o Expander no frame
    /// seguinte ao clique de fechar ("se desplegando e plegando sozinho").</summary>
    private readonly Dictionary<string, bool> _sectionWasEnabled = new(StringComparer.Ordinal);

    /// <summary>Abre a seção UMA vez por ativação do módulo. Enquanto o
    /// módulo segue ligado, o estado do Expander é do usuário — recolher
    /// manualmente persiste até o módulo desligar e religar.</summary>
    private void AutoExpandSectionOnce(Expander? exp, bool enabled, string key)
    {
        if (exp == null) return;
        var was = _sectionWasEnabled.TryGetValue(key, out var w) && w;
        _sectionWasEnabled[key] = enabled;
        if (enabled && !was && !exp.IsExpanded)
            exp.IsExpanded = true;
    }

    private void UpdateChromeVisibility()
    {
        var show = _output?.IsFullscreen != true;
        var v = show ? Visibility.Visible : Visibility.Collapsed;
        ChromeTop.Visibility = v;
        ChromeLeft.Visibility = v;
        ChromeRight.Visibility = v;
        ChromeVt.Visibility = v;
        ChromeStrips.Visibility = v;
        ChromeFooter.Visibility = v;
        ChromeVf.Visibility = v;
    }

    private string _wallPanelSig = "";

    /// <summary>Wall cell → scene assignment rows in the inspector (// WALL).</summary>
    private void RefreshWallPanel()
    {
        if (WallCellsPanel == null || _project == null) return;
        var wall = _project.Current.Wall;
        // Antes do early-return do sig: o helper precisa ver o estado
        // enabled todo refresh para detectar a transição off→on.
        AutoExpandSectionOnce(WallSectionExp, wall.Enabled, "wall");
        var sceneCount = _project.Current.Scenes.Count;
        var cells = WallCellCount(wall);
        var sig = $"{wall.Enabled}|{wall.Quadrants}|{wall.ConsoleScreen}|{wall.Mirror}|{cells}|{sceneCount}|" +
                  string.Join(',', wall.Scenes) + "|" + string.Join(',', wall.Shaders ?? new()) + "|" +
                  string.Join(',', _shader?.Entries.Select(e => e.FileName) ?? Enumerable.Empty<string>()) + "|" +
                  string.Join(',', _project.Current.Scenes.Select(s => s.Name)) + "|" +
                  string.Join(',', _project.Current.Scenes.Select(s => s.GenMode));
        if (sig == _wallPanelSig) return;
        _wallPanelSig = sig;

        WallCellsPanel.Children.Clear();
        WallCellsPanel.Children.Add(WallAction("Abrir Video Wall e saídas…", () => WallShaders_Click(this, new RoutedEventArgs())));
        if (!wall.Enabled)
        {
            WallInfoText.Text = "off — W ou WALL liga";
            return;
        }

        if (wall.Quadrants)
        {
            WallInfoText.Text = "Mosaico 2×2 ativo";
            WallCellsPanel.Children.Add(new TextBlock
            {
                Text = "Use o painel Video Wall para fontes, shaders e solo de cada área.",
                FontSize = 13, Foreground = (Brush)FindResource("Faint"), TextWrapping = TextWrapping.Wrap
            });
            return;
        }
        var consoleMode = wall.ConsoleScreen >= 0;
        var modeBtn = new Button
        {
            Content = consoleMode ? "MODO: CONSOLE+OUTPUT" : "MODO: CÉLULAS",
            Style = (Style)FindResource("PanelBtn"), Padding = new Thickness(8, 3, 8, 3),
            FontSize = 12, HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 5),
            ToolTip = consoleMode
                ? "Console+output: um programa na união das telas, UI confinada à tela de console"
                : "Células: cada tela mostra uma cena própria (sem UI)"
        };
        modeBtn.Click += (_, _) =>
        {
            var w3 = _project!.Current.Wall;
            w3.ConsoleScreen = w3.ConsoleScreen >= 0 ? -1 : (w3.Screens.Count > 0 ? w3.Screens[0] : 0);
            _project.MarkDirty("wall-mode");
            SyncChromeBounds();
            _wallPanelSig = "";
            RefreshWallPanel();
        };
        WallCellsPanel.Children.Add(modeBtn);

        if (consoleMode)
        {
            WallInfoText.Text = "console+output";
            WallCellsPanel.Children.Add(new TextBlock
            {
                Text = "programa único na união das telas — sem células por tela",
                Style = (Style)FindResource("Mono"), FontSize = 12,
                Foreground = (Brush)FindResource("Faint"), TextWrapping = TextWrapping.Wrap
            });
            return;
        }
        WallInfoText.Text = wall.Quadrants ? "quadrantes 2x2" : $"telas={cells}";

        var mirrorBtn = new Button
        {
            Content = wall.Mirror ? "MIRROR: ON (cena ativa em todas)" : "MIRROR: OFF (cena por célula)",
            Style = (Style)FindResource(wall.Mirror ? "SegBtnOn" : "PanelBtn"),
            Padding = new Thickness(8, 3, 8, 3), FontSize = 12,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 5),
            ToolTip = "Mirror: todas as células mostram a cena ativa (programa único); " +
                      "OFF volta à atribuição por célula abaixo"
        };
        mirrorBtn.Click += (_, _) =>
        {
            var w4 = _project!.Current.Wall;
            w4.Mirror = !w4.Mirror;
            _project.MarkDirty("wall-mirror");
            _wallPanelSig = "";
            RefreshWallPanel();
        };
        WallCellsPanel.Children.Add(mirrorBtn);

        if (cells <= 0)
        {
            WallCellsPanel.Children.Add(new TextBlock
            {
                Text = "sem células — verifique as telas",
                Style = (Style)FindResource("Mono"), FontSize = 12,
                Foreground = (Brush)FindResource("Faint")
            });
            return;
        }

        WallCellsPanel.Children.Add(new TextBlock
        {
            Text = "Shader por tela",
            FontSize = 15, FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("Amber"), Margin = new Thickness(0, 5, 0, 3)
        });
        WallCellsPanel.Children.Add(new TextBlock
        {
            Text = "Escolha um efeito independente para cada área.", FontSize = 12,
            Foreground = (Brush)FindResource("Faint"), TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 6)
        });
        wall.Shaders ??= new List<string>();
        while (wall.Shaders.Count < cells) wall.Shaders.Add("");
        for (var i = 0; i < cells; i++)
        {
            var index = i;
            var selected = wall.Shaders[i] ?? "";
            var group = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            var position = wall.Quadrants ? (i < 2 ? "superior " : "inferior ") + (i % 2 == 0 ? "esquerda" : "direita") : "";
            group.Children.Add(new TextBlock
            {
                Text = $"Tela {i + 1}  {position}", FontSize = 13, FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("Amber"), Margin = new Thickness(0, 0, 0, 3)
            });
            var combo = new System.Windows.Controls.ComboBox { FontSize = 13, MinHeight = 29, HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch };
            var choices = new List<(string File, string Label)> { ("", "Herdar shader global"), (WallSettings.NoShader, "Sem shader") };
            if (_shader != null)
                choices.AddRange(_shader.Entries.Select(e => (e.FileName, e.FileName)));
            if (!choices.Any(c => string.Equals(c.File, selected, StringComparison.OrdinalIgnoreCase)))
                choices.Add((selected, "Ausente: " + selected));
            foreach (var choice in choices) combo.Items.Add(choice.Label);
            combo.SelectedIndex = choices.FindIndex(c => string.Equals(c.File, selected, StringComparison.OrdinalIgnoreCase));
            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedIndex < 0) return;
                _project!.Current.Wall.Shaders[index] = choices[combo.SelectedIndex].File;
                _project.MarkDirty("wall-shader");
                _wallPanelSig = "";
            };
            group.Children.Add(combo);
            var preview = new System.Windows.Controls.Button { Content = "Miniaturas…",
                Style = (Style)FindResource("SegBtn"), FontSize = 12,
                Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
            preview.Click += (_, _) => OpenShaderBrowser($"Tela {index + 1}",
                choices[combo.SelectedIndex >= 0 ? combo.SelectedIndex : 0].File, file =>
                {
                    var selectedIndex = choices.FindIndex(c => string.Equals(c.File, file, StringComparison.OrdinalIgnoreCase));
                    if (selectedIndex >= 0) combo.SelectedIndex = selectedIndex;
                });
            group.Children.Add(preview);
            WallCellsPanel.Children.Add(group);
        }

        if (wall.Mirror)
        {
            WallCellsPanel.Children.Add(new TextBlock
            {
                Text = "cena ativa replicada em todas as células — troque de cena no deck",
                Style = (Style)FindResource("Mono"), FontSize = 12,
                Foreground = (Brush)FindResource("Faint"), TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        while (wall.Scenes.Count < cells) wall.Scenes.Add(wall.Scenes.Count);
        for (var i = 0; i < cells; i++)
        {
            var cellIndex = i;
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            row.Children.Add(new TextBlock
            {
                Text = $"C{i + 1:D2}", Style = (Style)FindResource("Mono"), FontSize = 12,
                Foreground = (Brush)FindResource("Amber"), Width = 26, VerticalAlignment = VerticalAlignment.Center
            });
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            for (var s = 0; s < sceneCount; s++)
            {
                var sceneIdx = s;
                var active = NormSceneIndex(wall.Scenes[i], sceneCount) == s;
                var btn = new Button
                {
                    Content = $"{s + 1:D2}", Style = (Style)FindResource(active ? "SegBtnOn" : "SegBtn"),
                    Padding = new Thickness(6, 2, 6, 2), FontSize = 12, Margin = new Thickness(0, 0, 3, 0),
                    ToolTip = $"Atribui a cena {s + 1:D2} a esta célula do video wall"
                };
                btn.Click += (_, _) =>
                {
                    var w2 = _project.Current.Wall;
                    while (w2.Scenes.Count < cells) w2.Scenes.Add(w2.Scenes.Count);
                    w2.Scenes[cellIndex] = sceneIdx;
                    _project.MarkDirty("wall-scene");
                    _scenes?.InvalidateWallCache();
                    _wallPanelSig = "";
                    RefreshWallPanel();
                };
                btns.Children.Add(btn);
            }
            // Per-cell generative override: edits the assigned scene's
            // gen_mode (null = inherit global). Cycle: inherit -> mode1..N.
            var assignedScene = NormSceneIndex(wall.Scenes[i], sceneCount);
            var sceneData = _project.Current.Scenes[assignedScene];
            var genBtn = new Button
            {
                Content = "G:" + (string.IsNullOrWhiteSpace(sceneData.GenMode) ? "·" : sceneData.GenMode),
                Style = (Style)FindResource(string.IsNullOrWhiteSpace(sceneData.GenMode) ? "PanelBtn" : "SegBtnOn"),
                Padding = new Thickness(6, 2, 6, 2), FontSize = 12, Margin = new Thickness(4, 0, 0, 0),
                ToolTip = $"generative mode da cena {assignedScene + 1:D2} nesta célula — " +
                          "cicla: herdar global → modos → herdar"
            };
            genBtn.Click += (_, _) =>
            {
                var sd = _project.Current.Scenes[assignedScene];
                var modes = Generative.GenerativeModule.Modes;
                var cur = Array.IndexOf(modes, sd.GenMode ?? "");
                sd.GenMode = cur < 0 ? modes[0]
                    : cur + 1 >= modes.Length ? null : modes[cur + 1];
                _project.MarkDirty("scene-genmode");
                _wallPanelSig = "";
                RefreshWallPanel();
            };
            btns.Children.Add(genBtn);
            DockPanel.SetDock(row.Children[0], Dock.Left);
            row.Children.Add(btns);
            WallCellsPanel.Children.Add(row);
        }
    }

    private int WallCellCount(WallSettings wall)
    {
        if (wall.ConsoleScreen >= 0) return 0;
        if (wall.Quadrants) return 4;
        return _output?.WallCells?.Count ?? 0;
    }

    private bool _refreshingConsoleUi;

    /// <summary>Callback do OutputModule quando o modo tela cheia muda.
    /// Em tela cheia o chrome some e o timer para de re-renderizar painéis;
    /// ao voltar, sincroniza a UI na hora (sem flicker de 500 ms defasado).</summary>
    private void OnOutputChromeChanged()
    {
        UpdateChromeVisibility();
        if (_initialized && _output?.IsFullscreen != true)
        {
            _wallPanelSig = "";
            _programOutScreenSig = "";
            RefreshConsoleUi();
        }
    }

    /// <summary>Timer de 500 ms: em tela cheia do console (chrome oculto) não
    /// há painel na tela — pular o refresh libera a thread de UI para o
    /// render/present da saída. Ao sair, OnOutputChromeChanged() sincroniza.</summary>
    private void OnUiTimerTick()
    {
        if (_output?.IsFullscreen == true) return;
        RefreshConsoleUi(timerTick: true);
    }

    private void RefreshConsoleUi(bool timerTick = false)
    {
        if (_refreshingConsoleUi) return;
        _refreshingConsoleUi = true;
        try
        {
            // No tick periódico só atualiza o que está visível: aba ativa do
            // inspetor e o pane do strip inferior (Efeitos ou Linha do tempo).
            // Chamadas explícitas (troca de aba, projeto, handlers) passam
            // timerTick=false e atualizam tudo — inclusive auto-expand.
            var tab = _activeInspectorTab;
            var effectsVisible = GlobalEffectsPane?.Visibility != Visibility.Collapsed;
            var timelineVisible = TimelinePane?.Visibility != Visibility.Collapsed;

            if (!timerTick || tab == "fontes") RefreshKinectSourceStatus();
            UpdateChromeVisibility();
            RefreshWorkspaceMode();
            if (_project?.Current != null)
                ProjectNameText.Text = _project.Current.Name;

            UpdateProjectFingerprint();
            UpdateRecordUi();
            RefreshSceneList();
            RefreshLayers();
            if (!timerTick || tab == "mapa")
            {
                RefreshLayerMatrix();
                RefreshMappingContext();
            }
            if (!timerTick || tab == "saida")
            {
                RefreshWallPanel();
                RefreshProgramOutPanel();
                SyncOutputTransformUi();
            }
            RefreshTransport();
            if (!timerTick || effectsVisible) RefreshGenerativePanel();
            if (!timerTick || timelineVisible) RefreshCinemaPanel();
            else RefreshCinemaGlyph();
            RefreshAudioPanel();
            if (!timerTick || tab == "sistema")
            {
                RefreshSchedulerPanel();
                RefreshOscPanel();
            }
            if (!timerTick || tab == "luz") RefreshLightingPanel();
            RefreshTopReadouts();
            SyncChromeBounds();
            RefreshGoLiveBtn();
        }
        finally { _refreshingConsoleUi = false; }
    }


    private void RefreshDualMonitors()
    {
        if (PreviewMonitorCard == null) return;
        var mapping = string.Equals(_workspaceMode, "mapping", StringComparison.OrdinalIgnoreCase);
        // Live Deck: no mapping stage o PREVIEW sai de cena e o PROGRAM
        // (canvas GL) fica — o operador precisa ver o output enquanto mapeia.
        PreviewMonitorCard.Visibility = mapping ? Visibility.Collapsed : Visibility.Visible;
        if (mapping) return;

        // PREVIEW is a non-committed projection of the same render graph that
        // feeds the COMPOSITION below it — or, while auditioning a non-active
        // scene, the audition scene's own render (Arena on-deck). The label
        // says which contract it honours so the operator never has to guess
        // whether the two monitors can disagree.
        var diverged = _scenes?.PreviewDiverges == true;
        var editIndex = _scenes?.EditingSceneIndex ?? -1;
        if (PreviewModeTag != null)
            PreviewModeTag.Text = diverged ? "CENA EM AUDIÇÃO" : "Igual ao programa";
        var draftCount = _scenes?.PendingDraftCount ?? 0;
        if (TakeSceneBtn != null)
        {
            TakeSceneBtn.Visibility = diverged ? Visibility.Visible : Visibility.Collapsed;
            TakeSceneBtn.Content = draftCount > 0
                ? $"TAKE → C{editIndex + 1:D2} (+{draftCount}✎)"
                : $"TAKE → C{editIndex + 1:D2}";
        }
        if (DiscardDraftBtn != null)
            DiscardDraftBtn.Visibility = diverged && draftCount > 0
                ? Visibility.Visible : Visibility.Collapsed;
        var advanced = _advancedOutput;
        var compositionState = advanced?.UseUvRemap == true
            ? "UV remap"
            : advanced?.Enabled == true
                ? "advanced output"
                : "live composition";
        var compositionFboState = _render?.CompositionOutputReady == true ? "FBO ready" : "FBO standby";
        if (ProgramStatusText != null)
            ProgramStatusText.Text = $"programa · {compositionState} · {compositionFboState}";

        var previewSynced = _render?.IsPreviewSynchronized == true;
        var previewState = !previewSynced
            ? "desatualizado"
            : _render?.MasterCompositionReady == true
                ? diverged ? "audição ativa" : "cópia sincronizada"
                : "FBO standby";
        var sceneIndex = diverged ? editIndex : (_scenes?.ActiveSceneIndex ?? -1);
        var scene = _project?.Current.Scenes.ElementAtOrDefault(sceneIndex);
        var source = scene == null
            ? "scene --"
            : scene.Layers.Count == 0
                ? $"{scene.Name} · no source"
                : $"{scene.Name} · {scene.Layers.Count} layer(s)";
        PreviewMonitorText.Text = diverged
            ? $"{source} · em edição — TAKE leva ao programa{(draftCount > 0 ? $" · {draftCount} layer(s) em rascunho" : "")} · {previewState}"
            : $"{source} · espelho da composition · {previewState}";

        // Global FX badge: generative (G) and shader (S) post-passes cover the
        // WHOLE frame on top of the layers — if the picture looks "processed"
        // beyond recognition, this tag says why. Amber = attention.
        var fxParts = new List<string>(2);
        if (_generative is { Enabled: true }) fxParts.Add($"GEN:{_generative.Mode}");
        if (_shader is { Enabled: true }) fxParts.Add($"SHADER:{_shader.ActiveFile ?? "on"}");
        var fxText = fxParts.Count > 0 ? "FX " + string.Join("+", fxParts) : "";
        if (PreviewFxBadge != null)
        {
            PreviewFxBadge.Text = fxText;
            PreviewFxBadge.Visibility = fxParts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        if (ProgramFxBadge != null)
        {
            ProgramFxBadge.Text = fxText;
            ProgramFxBadge.Visibility = fxParts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        RefreshLayerOverlays();
    }

    // Preview monitor: WriteableBitmap persistente. Antes cada captura
    // (~4Hz) alocava um byte[] top-down novo + BitmapSource.Create + Freeze —
    // ~16MB de lixo por segundo só neste painel, pressão de GC constante.
    // O buffer do renderer é bottom-up; o ScaleY=-1 do PreviewMonitorImage
    // corrige a orientação sem cópia de flip.
    private WriteableBitmap? _previewMonitorBitmap;
    private int _previewMonitorW;
    private int _previewMonitorH;

    private void OnMonitorFramesReady(byte[] preview, byte[] composition, int width, int height)
    {
        if (width <= 0 || height <= 0 || preview.Length < width * height * 4) return;
        if (_previewMonitorBitmap == null || _previewMonitorW != width || _previewMonitorH != height)
        {
            _previewMonitorBitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
            _previewMonitorW = width;
            _previewMonitorH = height;
            PreviewMonitorImage.Source = _previewMonitorBitmap;
        }
        _previewMonitorBitmap.WritePixels(new Int32Rect(0, 0, width, height), preview, width * 4, 0);
        if (width != _monitorFrameW || height != _monitorFrameH)
        {
            _monitorFrameW = width;
            _monitorFrameH = height;
            RefreshLayerOverlays();
        }
    }

    private int _monitorFrameW;
    private int _monitorFrameH;

    /// <summary>
    /// OBS-style scene-item bounds (ver REFERENCES: OBS sources guide —
    /// selected source gets a bounding box in the preview): every visible
    /// layer of the audition/editing scene gets a thin outline so the
    /// operator can see WHERE each source lives; the selected layer gets the
    /// bright outline + label and is draggable/resizable (draft-aware).
    /// The PROGRAM monitor is the GL canvas itself (HwndHost) — WPF cannot
    /// overlay it, so bounds live on PREVIEW only.
    /// Pure WPF overlay — never touches GL/FBOs, so it cannot leak into
    /// program-out, recording or NDI.
    /// </summary>
    // Assinatura do overlay: RefreshConsoleUi roda ~8x/s no _uiTimer e antes
    // reconstruía o canvas inteiro (Clear + Border/Rectangle/TextBlock novos
    // por layer) mesmo sem nada ter mudado — medido no dotnet-stack como
    //DependencyObject.SetValue storm + TextBlock layout no UI thread,
    // disputando a fila Render com o render timer. O visual do overlay só
    // depende dos inputs abaixo; fora de mudança real o rebuild é no-op.
    private string? _overlaySig;

    private void RefreshLayerOverlays()
    {
        if (_layerBoundsDragging) return; // drag em curso — o grupo se move sozinho
        if (_scenes == null)
        {
            if (PreviewLayerOverlay != null && PreviewLayerOverlay.Children.Count != 0)
                PreviewLayerOverlay.Children.Clear();
            _overlaySig = null;
            return;
        }
        var editLayers = _scenes.EditingLayers;
        var sig = BuildOverlaySignature(editLayers);
        if (sig == _overlaySig) return;
        _overlaySig = sig;
        BuildLayerOverlay(PreviewLayerOverlay, editLayers, _selectedLayerIndex, isPreview: true, interactive: true);
    }

    private string BuildOverlaySignature(IReadOnlyList<SceneLayer> layers)
    {
        var canvas = PreviewLayerOverlay;
        var inv = CultureInfo.InvariantCulture;
        var sb = new System.Text.StringBuilder(128);
        sb.Append(canvas?.ActualWidth ?? 0).Append('x').Append(canvas?.ActualHeight ?? 0)
          .Append('|').Append(_monitorFrameW).Append('x').Append(_monitorFrameH)
          .Append('|').Append(_selectedLayerIndex)
          .Append('|').Append((int)(_render?.MediaMode ?? MediaFillMode.Fill))
          .Append('|').Append(_workspaceMode);
        foreach (var layer in layers)
        {
            var d = layer.Data;
            if (d == null) { sb.Append("|null"); continue; }
            sb.Append('|').Append(d.Visible ? '1' : '0')
              .Append(d.RectX.ToString("F3", inv)).Append(d.RectY.ToString("F3", inv))
              .Append(d.RectW.ToString("F3", inv)).Append(d.RectH.ToString("F3", inv))
              .Append(d.FitMode).Append(d.GenMode).Append(d.Name)
              .Append(d.TransformScaleX.ToString("F2", inv)).Append(d.TransformScaleY.ToString("F2", inv))
              .Append(d.TransformRotation.ToString("F1", inv))
              .Append('|').Append(layer.Source?.Width ?? 0).Append('x').Append(layer.Source?.Height ?? 0)
              .Append(_scenes!.HasLayerDraft(d.Id) ? "D" : "-");
        }
        return sb.ToString();
    }

    /// <summary>Shared UniformToFill transform: normalized frame coords → control px.</summary>
    private bool TryGetOverlayTransform(Canvas canvas, out double scale, out double ox, out double oy)
    {
        scale = ox = oy = 0;
        var cw = canvas.ActualWidth;
        var ch = canvas.ActualHeight;
        if (cw <= 1 || ch <= 1 || _monitorFrameW <= 0 || _monitorFrameH <= 0) return false;
        var fw = (double)_monitorFrameW;
        var fh = (double)_monitorFrameH;
        scale = Math.Max(cw / fw, ch / fh);
        ox = (cw - fw * scale) / 2.0;
        oy = (ch - fh * scale) / 2.0;
        return true;
    }

    /// <summary>
    /// Mirror of RenderModule.GetLayerQuad in overlay pixel space: returns the
    /// quad the renderer actually draws for the layer. "fit" letterboxes the
    /// source inside the rect (aspect-preserved, centered); "cover"/"stretch"
    /// and generative clips fill the whole rect.
    /// </summary>
    private void GetOverlayQuadPx(SceneLayer layer, double rx, double ry, double rw, double rh,
        double dispW, double dispH,
        out double qx, out double qy, out double qw, out double qh)
    {
        qx = rx * dispW; qy = ry * dispH; qw = rw * dispW; qh = rh * dispH;
        var data = layer.Data;
        if (data == null || !string.IsNullOrEmpty(data.GenMode)) return;
        var mode = LayerData.NormalizeFitMode(data.FitMode) ?? (_render?.MediaMode == Vj_S0le_0.Render.MediaFillMode.Fit ? "cover" : "fit");
        var sw = layer.Source?.Width ?? 0;
        var sh = layer.Source?.Height ?? 0;
        if (mode == "native" && sw > 0 && sh > 0 && _monitorFrameW > 0 && _monitorFrameH > 0)
        {
            var scaleX = dispW / _monitorFrameW; var scaleY = dispH / _monitorFrameH;
            qw = sw * scaleX; qh = sh * scaleY;
            qx += (rw * dispW - qw) / 2.0; qy += (rh * dispH - qh) / 2.0;
            return;
        }
        if (!OverlayFitLocksAspect(layer)) return;
        if (sw <= 0 || sh <= 0 || qw <= 0 || qh <= 0) return;
        var srcAspect = (double)sw / sh;
        var rectAspect = qw / qh;
        double aw, ah;
        if (srcAspect > rectAspect) { aw = qw; ah = qw / srcAspect; }
        else { ah = qh; aw = qh * srcAspect; }
        qx += (qw - aw) / 2.0;
        qy += (qh - ah) / 2.0;
        qw = aw; qh = ah;
    }

    /// <summary>
    /// True when the layer's effective fit mode letterboxes the source inside
    /// its rect — same rule as RenderModule.EffectiveFitMode (per-layer
    /// fit_mode wins; null inherits the global MediaMode).
    /// </summary>
    private bool OverlayFitLocksAspect(SceneLayer layer)
    {
        var fit = LayerData.NormalizeFitMode(layer.Data?.FitMode);
        var mode = fit ?? (_render?.MediaMode == Vj_S0le_0.Render.MediaFillMode.Fit ? "cover" : "fit");
        return mode == "fit";
    }

    private void BuildLayerOverlay(Canvas canvas, IReadOnlyList<SceneLayer> layers, int selectedIndex, bool isPreview, bool interactive)
    {
        if (canvas == null) return;
        canvas.Children.Clear();
        if (!TryGetOverlayTransform(canvas, out var scale, out var ox, out var oy) || layers.Count == 0) return;
        var dispW = _monitorFrameW * scale;
        var dispH = _monitorFrameH * scale;

        var dimStroke = new SolidColorBrush(Color.FromArgb(0x59, 0x45, 0xD2, 0xFF));
        dimStroke.Freeze();
        var selStroke = new SolidColorBrush(Color.FromArgb(0xE6, 0x45, 0xD2, 0xFF));
        selStroke.Freeze();

        for (var i = 0; i < layers.Count; i++)
        {
            var data = layers[i].Data;
            if (data == null || !data.Visible) continue;
            var rx = Math.Clamp(data.RectX, 0.0, 1.0);
            var ry = Math.Clamp(data.RectY, 0.0, 1.0);
            var rw = Math.Clamp(data.RectW, 0.0, 1.0);
            var rh = Math.Clamp(data.RectH, 0.0, 1.0);
            if (rw <= 0.001 || rh <= 0.001) continue;

            // Bounds = o quad VISÍVEL (o que o RenderModule desenha), não o
            // rect cru: em modo "fit" a mídia é letterboxed DENTRO do rect e
            // os handles fora do quad ficavam "fora do vídeo" (queixa real).
            GetOverlayQuadPx(layers[i], rx, ry, rw, rh, dispW, dispH,
                out var qfx, out var qfy, out var qfw, out var qfh);
            var x = ox + qfx;
            var y = oy + qfy;
            var w = qfw;
            var h = qfh;
            var x0 = Math.Max(0, x);
            var y0 = Math.Max(0, y);
            var x1 = Math.Min(canvas.ActualWidth, x + w);
            var y1 = Math.Min(canvas.ActualHeight, y + h);
            if (x1 - x0 < 2 || y1 - y0 < 2) continue;

            var selected = i == selectedIndex;
            var hasDraft = isPreview && _scenes != null && _scenes.HasLayerDraft(data.Id);

            if (!selected || !interactive)
            {
                var rect = new System.Windows.Shapes.Rectangle
                {
                    Width = x1 - x0,
                    Height = y1 - y0,
                    Stroke = selected ? selStroke : dimStroke,
                    StrokeThickness = selected ? 2 : 1,
                    Opacity = selected ? 1.0 : 0.8,
                    IsHitTestVisible = false
                };
                if (hasDraft)
                    rect.StrokeDashArray = new DoubleCollection { 4, 3 };
                Canvas.SetLeft(rect, x0);
                Canvas.SetTop(rect, y0);
                canvas.Children.Add(rect);
                if (interactive)
                {
                    // OBS-style: clicking another layer's bounds selects it.
                    var hit = new System.Windows.Shapes.Rectangle
                    {
                        Width = x1 - x0,
                        Height = y1 - y0,
                        Fill = Brushes.Transparent,
                        Tag = i,
                        Cursor = System.Windows.Input.Cursors.Hand
                    };
                    hit.MouseLeftButtonDown += LayerBoundsHit_Down;
                    Canvas.SetLeft(hit, x0);
                    Canvas.SetTop(hit, y0);
                    canvas.Children.Add(hit);
                }
                continue;
            }

            // Selected layer on the editing surface: interactive group —
            // drag inside moves the rect, edge/corner handles resize it.
            // Grid stretches outline+hit to the group rect; handles align to
            // the 8 anchor points fully inside the bounds.
            var group = new Grid
            {
                Width = x1 - x0,
                Height = y1 - y0,
                Tag = i,
                RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
                RenderTransform = new TransformGroup
                {
                    Children = new TransformCollection
                    {
                        new ScaleTransform(Math.Clamp(data.TransformScaleX, 0.1, 4.0), Math.Clamp(data.TransformScaleY, 0.1, 4.0)),
                        new RotateTransform(Math.Clamp(data.TransformRotation, -180.0, 180.0))
                    }
                }
            };
            var outline = new System.Windows.Shapes.Rectangle
            {
                Stroke = selStroke,
                StrokeThickness = 2,
                IsHitTestVisible = false
            };
            if (hasDraft)
                outline.StrokeDashArray = new DoubleCollection { 4, 3 };
            var hitArea = new System.Windows.Shapes.Rectangle
            {
                Fill = Brushes.Transparent,
                Cursor = System.Windows.Input.Cursors.SizeAll,
                Tag = "move"
            };
            hitArea.MouseLeftButtonDown += LayerBoundsHit_Down;
            group.Children.Add(outline);
            group.Children.Add(hitArea);

            var handleCursor = new (string Kind, System.Windows.HorizontalAlignment HA,
                System.Windows.VerticalAlignment VA, System.Windows.Input.Cursor Cursor)[]
            {
                ("nw", System.Windows.HorizontalAlignment.Left,   System.Windows.VerticalAlignment.Top,    System.Windows.Input.Cursors.SizeNWSE),
                ("n",  System.Windows.HorizontalAlignment.Center, System.Windows.VerticalAlignment.Top,    System.Windows.Input.Cursors.SizeNS),
                ("ne", System.Windows.HorizontalAlignment.Right,  System.Windows.VerticalAlignment.Top,    System.Windows.Input.Cursors.SizeNESW),
                ("e",  System.Windows.HorizontalAlignment.Right,  System.Windows.VerticalAlignment.Center, System.Windows.Input.Cursors.SizeWE),
                ("se", System.Windows.HorizontalAlignment.Right,  System.Windows.VerticalAlignment.Bottom, System.Windows.Input.Cursors.SizeNWSE),
                ("s",  System.Windows.HorizontalAlignment.Center, System.Windows.VerticalAlignment.Bottom, System.Windows.Input.Cursors.SizeNS),
                ("sw", System.Windows.HorizontalAlignment.Left,   System.Windows.VerticalAlignment.Bottom, System.Windows.Input.Cursors.SizeNESW),
                ("w",  System.Windows.HorizontalAlignment.Left,   System.Windows.VerticalAlignment.Center, System.Windows.Input.Cursors.SizeWE),
            };
            foreach (var hd in handleCursor)
            {
                var handle = new System.Windows.Shapes.Rectangle
                {
                    Width = 9,
                    Height = 9,
                    Fill = selStroke,
                    Stroke = new SolidColorBrush(Color.FromArgb(0xFF, 0x0E, 0x12, 0x18)),
                    StrokeThickness = 1,
                    HorizontalAlignment = hd.HA,
                    VerticalAlignment = hd.VA,
                    Cursor = hd.Cursor,
                    Tag = hd.Kind
                };
                handle.MouseLeftButtonDown += LayerBoundsHit_Down;
                group.Children.Add(handle);
            }

            var label = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xCC, 0x0E, 0x12, 0x18)),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(4, 1, 4, 1),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                VerticalAlignment = System.Windows.VerticalAlignment.Top,
                Margin = new Thickness(3, 3, 0, 0),
                IsHitTestVisible = false
            };
            label.Child = new TextBlock
            {
                Text = $"L{i + 1:D2} {data.Name}",
                FontSize = 12,
                FontFamily = new FontFamily("Consolas"),
                Foreground = selStroke,
                IsHitTestVisible = false
            };
            group.Children.Add(label);

            Canvas.SetLeft(group, x0);
            Canvas.SetTop(group, y0);
            canvas.Children.Add(group);
        }
    }

}
