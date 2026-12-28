using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vj_S0le_0.Media;
using Vj_S0le_0.Output;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 16 — PROGRAM OUT: janela dedicada de feed limpo
/// (OnProgramFramesReady, resolucao, screen, OpenProgramOut). Campos
/// _programOutWindow/_syncingProgramOut/_programOutScreenSig migraram
/// junto; zero mudanca de logica (partial class).
/// </summary>
public partial class MainWindow
{
    // ================= PROGRAM OUT (clean feed dedicado) =================

    private ProgramOutWindow? _programOutWindow;
    private bool _syncingProgramOut;
    private string _programOutScreenSig = "";

    private void OnProgramFramesReady(byte[] bgra, int w, int h)
        => _programOutWindow?.SetFrame(bgra, w, h);

    /// <summary>Captura do program-out no tamanho pixel da area cliente da
    /// janela de saida: o presenter GDI faz BitBlt 1:1 em vez de StretchBlt.</summary>
    private void PushProgramCaptureTarget()
    {
        if (_render == null) return;
        var (cw, ch) = _programOutWindow?.ClientPixelSize ?? (0, 0);
        _render.SetProgramCaptureTarget(cw, ch);
    }

    private static (int W, int H) ResolveProgramRes(string? resArg)
        => resArg switch
        {
            "1080p" or "hd" => (1920, 1080),
            "1440p" or "qhd" => (2560, 1440),
            "4k" or "uhd" => (3840, 2160),
            _ => (0, 0),
        };

    /// <summary>Effective program render size: stored 0x0 ("native") resolves
    /// to the target display's own resolution.</summary>
    private (int W, int H) EffectiveProgramRes(int storedW, int storedH, int screenIndex)
    {
        if (storedW > 0 && storedH > 0) return (storedW, storedH);
        try
        {
            var screens = System.Windows.Forms.Screen.AllScreens;
            var idx = screenIndex >= 0 && screenIndex < screens.Length ? screenIndex : 0;
            var b = screens[idx].Bounds;
            return (b.Width, b.Height);
        }
        catch { return (1920, 1080); }
    }

    private void ApplyProgramOutRenderSize()
    {
        var po = _project?.Current.ProgramOut;
        if (po == null || _render == null) return;
        var (w, h) = EffectiveProgramRes(po.Width, po.Height, po.Screen);
        _render.SetProgramOutput(w, h);
    }

    /// <summary>Open (or re-target) the dedicated clean-feed window and push
    /// the program resolution into the renderer.</summary>
    /// <summary>Resolve the program-out target screen index: prefer the
    /// persisted DeviceName (stable across hot-plug index reshuffles), then
    /// the stored index, then the first non-primary display, then primary.</summary>
    private static int ResolveProgramOutScreenIndex(ProgramOutSettings? po, System.Windows.Forms.Screen[] screens)
    {
        if (screens.Length == 0) return -1;
        if (po?.ScreenDevice is { Length: > 0 } dev)
        {
            var byName = Array.FindIndex(screens, s =>
                string.Equals(s.DeviceName, dev, StringComparison.OrdinalIgnoreCase));
            if (byName >= 0) return byName;
            // Dispositivo salvo não existe (projetor/desligado) -> não cair no console.
            return -1;
        }
        if (po != null && po.Screen >= 0 && po.Screen < screens.Length) return po.Screen;
        var nonPrimary = Array.FindIndex(screens, s => !s.Primary);
        return nonPrimary >= 0 ? nonPrimary : -1;
    }

    private void OpenProgramOut(int screenIndex, int width, int height)
    {
        if (_render == null) return;
        System.Windows.Forms.Screen[] screens;
        try { screens = System.Windows.Forms.Screen.AllScreens; }
        catch { StatusText.Text = "Status: program-out sem displays"; return; }
        if (screens.Length == 0) return;

        var idx = screenIndex;
        if (idx < 0 || idx >= screens.Length)
        {
            var poIn = _project?.Current.ProgramOut;
            idx = ResolveProgramOutScreenIndex(poIn, screens);
            if (idx < 0) idx = 0;
        }
        var screen = screens[idx];

        if (_programOutWindow == null)
        {
            _programOutWindow = new ProgramOutWindow();
            _programOutWindow.ClosedExternally += OnProgramOutClosedExternally;
            _programOutWindow.WallToggleRequested += ToggleWallQuick;
            _programOutWindow.Diagnostics = m => _logger?.Info(m);
        }
        _programOutWindow.ShowFullscreenOn(screen);
        PushProgramCaptureTarget();

        var po = _project?.Current.ProgramOut;
        if (po != null)
        {
            po.Screen = idx;
            po.ScreenDevice = screen.DeviceName;
            po.Width = width; po.Height = height;
        }
        ApplyProgramOutRenderSize();
        _project?.MarkDirty("program-out");
        _logger?.Info($"[Output] program-out on {screen.DeviceName} {screen.Bounds.Width}x{screen.Bounds.Height} res={width}x{height}");
        StatusText.Text = $"Status: PROGRAM OUT → {screen.DeviceName} ({width}x{height})";
        RefreshProgramOutPanel();
        RefreshGoLiveBtn();
    }

    /// <summary>Display topology changed (hot-plug / resolution / arrangement):
    /// re-resolve the program-out target by DeviceName and re-cover the screen.
    /// If the persisted target display vanished, suspend the window (the feed
    /// must never jump onto the console screen) and re-open automatically when
    /// the display comes back.</summary>
    private void OnDisplayTopologyChanged()
    {
        try
        {
            _logger?.Info("[Output] Display topology changed; re-resolving program-out");
            RefreshProgramOutPanel();
            var po = _project?.Current.ProgramOut;
            if (po == null || _render == null || !po.Enabled) return;

            System.Windows.Forms.Screen[] screens;
            try { screens = System.Windows.Forms.Screen.AllScreens; }
            catch { return; }
            if (screens.Length == 0) return;

            int targetIdx;
            if (po.ScreenDevice is { Length: > 0 } dev)
            {
                // Strict mode: the physical target is gone -> suspend, do NOT
                // fall back to the console/primary screen mid-show.
                targetIdx = Array.FindIndex(screens, s =>
                    string.Equals(s.DeviceName, dev, StringComparison.OrdinalIgnoreCase));
                if (targetIdx < 0)
                {
                    if (_programOutWindow != null)
                    {
                        _logger?.Warn($"[Output] program-out target {dev} disconnected; feed suspended");
                        _render.SetProgramCaptureTarget(0, 0);
                        _programOutWindow.CloseFromOwner();
                        _programOutWindow = null;
                        StatusText.Text = "Status: PROGRAM OUT suspenso (display removido)";
                    }
                    return;
                }
            }
            else
            {
                targetIdx = ResolveProgramOutScreenIndex(po, screens);
                if (targetIdx < 0) return;
            }
            var target = screens[targetIdx];

            if (_programOutWindow == null)
            {
                OpenProgramOut(targetIdx, po.Width, po.Height);
                return;
            }

            // Same device but bounds/resolution may have changed.
            var b = target.Bounds;
            var scale = OutputModule.DpiScaleAt(b.Left + b.Width / 2, b.Top + b.Height / 2);
            var needMove = Math.Abs(_programOutWindow.Left - b.Left / scale) > 0.5
                || Math.Abs(_programOutWindow.Top - b.Top / scale) > 0.5
                || Math.Abs(_programOutWindow.Width - b.Width / scale) > 0.5
                || Math.Abs(_programOutWindow.Height - b.Height / scale) > 0.5;
            var changed = po.Screen != targetIdx
                || !string.Equals(po.ScreenDevice, target.DeviceName, StringComparison.OrdinalIgnoreCase);
            if (!needMove && !changed) return;

            _programOutWindow.ShowFullscreenOn(target);
            PushProgramCaptureTarget();
            po.Screen = targetIdx;
            po.ScreenDevice = target.DeviceName;
            ApplyProgramOutRenderSize(); // native res (0x0) may follow the new display
            if (changed) _project?.MarkDirty("program-out");
            _logger?.Info($"[Output] program-out retargeted -> {target.DeviceName} {b.Width}x{b.Height}");
            StatusText.Text = $"Status: PROGRAM OUT → {target.DeviceName}";
            RefreshProgramOutPanel();
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Output] display topology handling failed: {ex.Message}");
        }
    }

    private void OnProgramOutClosedExternally()
    {
        // The window refused to close (e.Cancel) — treat as owner close.
        CloseProgramOut();
    }

    private void CloseProgramOut()
    {
        _render?.SetProgramCaptureTarget(0, 0);
        _render?.SetProgramOutput(0, 0);
        if (_programOutWindow != null)
        {
            _programOutWindow.CloseFromOwner();
            _programOutWindow = null;
        }
        if (_project != null)
        {
            _project.Current.ProgramOut.Enabled = false;
            _project.MarkDirty("program-out");
        }
        RefreshProgramOutPanel();
        RefreshGoLiveBtn();
    }

    /// <summary>Apply persisted program_out settings (startup + project load)
    /// and --program-out/--out-screen/--out-res args.</summary>
    private void ApplyProgramOutConfig()
    {
        var po = _project?.Current.ProgramOut;
        if (po == null || _render == null) return;
        if (_programOutRequested)
        {
            po.Enabled = true;
            if (_outScreenArg is { } os) po.Screen = os;
            var (rw, rh) = ResolveProgramRes(_outResArg);
            if (rw > 0) { po.Width = rw; po.Height = rh; }
        }
        if (!po.Enabled)
        {
            if (_programOutWindow != null) CloseProgramOut();
            else _render.SetProgramOutput(0, 0);
            return;
        }
        // Resolve via DeviceName first so a persisted target survives display
        // index reshuffles across reboots/hot-plugs.
        int idx = po.Screen;
        try
        {
            var screens = System.Windows.Forms.Screen.AllScreens;
            idx = ResolveProgramOutScreenIndex(po, screens);
            if (idx < 0)
            {
                // Alvo salvo não está conectado (ex.: projetor desligado). Não abrir
                // no console primário: suspende e reabre sozinho quando o display voltar.
                // (não desativa no projeto: mantém a intenção e reconecta no hot-plug.)
                _render.SetProgramCaptureTarget(0, 0);
                _render.SetProgramOutput(0, 0);
                if (_programOutWindow != null)
                {
                    _programOutWindow.CloseFromOwner();
                    _programOutWindow = null;
                }
                var dev = po.ScreenDevice is { Length: > 0 } d ? d : $"idx {po.Screen}";
                _logger?.Warn($"[Output] program-out target {dev} ausente; aguardando reconexao (UI no primario)");
                StatusText.Text = $"Status: PROGRAM OUT aguardando display ({dev})";
                RefreshProgramOutPanel();
                return;
            }
        }
        catch { /* fall back to stored index */ }
        OpenProgramOut(idx, po.Width, po.Height);
    }

    private void ProgramOutBtn_Click(object sender, RoutedEventArgs e)
    {
        var po = _project?.Current.ProgramOut;
        if (po == null) return;
        if (_programOutWindow != null) { CloseProgramOut(); return; }
        po.Enabled = true;
        if (po.Screen < 0)
        {
            // default target: first non-primary display
            try
            {
                var screens = System.Windows.Forms.Screen.AllScreens;
                po.Screen = Array.FindIndex(screens, s => !s.Primary) is { } i && i >= 0 ? i : 0;
            }
            catch { po.Screen = 0; }
        }
        OpenProgramOut(po.Screen, po.Width, po.Height);
    }

    private void ProgramOutScreen_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingProgramOut || _project?.Current.ProgramOut is not { } po) return;
        if (ProgramOutScreenCombo.SelectedItem is not ComboBoxItem { Tag: int idx }) return;
        po.Screen = idx;
        _project.MarkDirty("program-out-screen");
        if (_programOutWindow != null) OpenProgramOut(idx, po.Width, po.Height);
        RefreshProgramOutPanel();
    }

    private void ProgramOutRes_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingProgramOut || _project?.Current.ProgramOut is not { } po) return;
        if (ProgramOutResCombo.SelectedItem is not ComboBoxItem { Tag: string tag }) return;
        var parts = tag.Split('x');
        if (parts.Length != 2
            || !int.TryParse(parts[0], out var w) || !int.TryParse(parts[1], out var h)) return;
        po.Width = w;
        po.Height = h;
        _project.MarkDirty("program-out-res");
        if (_programOutWindow != null) ApplyProgramOutRenderSize();
        RefreshProgramOutPanel();
    }

    /// <summary>// PROGRAM OUT inspector row: screen list, resolution and
    /// live status. Runs inside the UI timer like the other panels.</summary>
    private void RefreshProgramOutPanel()
    {
        if (ProgramOutInfoText == null || ProgramOutScreenCombo == null) return;
        var po = _project?.Current.ProgramOut;
        var active = _programOutWindow != null;
        ProgramOutBtnText.Text = active ? "OUT ●" : "OUT";
        ProgramOutBtn.Style = (Style)FindResource(active ? "SegBtnOn" : "SegBtn");

        System.Windows.Forms.Screen[] screens;
        try { screens = System.Windows.Forms.Screen.AllScreens; }
        catch { screens = Array.Empty<System.Windows.Forms.Screen>(); }
        var sig = screens.Length + "|" + string.Join(";", screens.Select(s => s.DeviceName + s.Bounds + s.Primary));
        if (sig != _programOutScreenSig)
        {
            _programOutScreenSig = sig;
            _syncingProgramOut = true;
            try
            {
                ProgramOutScreenCombo.Items.Clear();
                for (var i = 0; i < screens.Length; i++)
                {
                    var s = screens[i];
                    ProgramOutScreenCombo.Items.Add(new ComboBoxItem
                    {
                        Content = $"{i + 1}: {s.DeviceName} {s.Bounds.Width}x{s.Bounds.Height}{(s.Primary ? " (console)" : "")}",
                        Tag = i
                    });
                }
            }
            finally { _syncingProgramOut = false; }
        }

        _syncingProgramOut = true;
        try
        {
            var sel = po?.Screen ?? -1;
            var found = false;
            for (var i = 0; i < ProgramOutScreenCombo.Items.Count; i++)
                if (ProgramOutScreenCombo.Items[i] is ComboBoxItem { Tag: int t } && t == sel)
                { ProgramOutScreenCombo.SelectedIndex = i; found = true; break; }
            if (!found && ProgramOutScreenCombo.Items.Count > 0) ProgramOutScreenCombo.SelectedIndex = 0;

            var tag = po is { Width: > 0, Height: > 0 } ? $"{po.Width}x{po.Height}" : "0x0";
            for (var i = 0; i < ProgramOutResCombo.Items.Count; i++)
                if (ProgramOutResCombo.Items[i] is ComboBoxItem { Tag: string rt } && rt == tag)
                { ProgramOutResCombo.SelectedIndex = i; break; }
        }
        finally { _syncingProgramOut = false; }

        if (active && po != null)
        {
            var (w, h) = EffectiveProgramRes(po.Width, po.Height, po.Screen);
            var name = screens.Length > po.Screen && po.Screen >= 0 ? screens[po.Screen].DeviceName : "?";
            ProgramOutInfoText.Text = $"{name} · {w}x{h}";
        }
        else ProgramOutInfoText.Text = "off";
        AutoExpandSectionOnce(ProgramOutSectionExp, active, "programout");
    }

    private void WallBtn_Click(object sender, RoutedEventArgs e) => ToggleWallQuick();

    private void GoLiveBtn_Click(object sender, RoutedEventArgs e) => ToggleProjectorFullscreen();

    private void ToggleProjectorFullscreen()
    {
        if (_project == null || _render == null) return;
        var next = new WallPresentation(_project.Current.Wall.Enabled && _project.Current.Wall.Quadrants, _programOutWindow != null).ToggleFullscreen();
        if (!next.External)
        {
            CloseProgramOut();
            StatusText.Text = "Saída em tela cheia encerrada. A prévia continua no console.";
        }
        else
        {
            var target = DefaultWallTarget();
            // On a single display, fullscreen is an explicit user action.
            // The output accepts Escape/F11 to return to the console.
            if (target < 0)
            {
                var screens = System.Windows.Forms.Screen.AllScreens;
                if (screens.Length == 1) target = 0;
            }
            if (target < 0)
            {
                StatusText.Text = "Selecione uma tela em Ajustes de saída para abrir a tela cheia.";
                WallShaders_Click(this, new RoutedEventArgs());
                return;
            }
            var po = _project.Current.ProgramOut;
            po.Enabled = true;
            OpenProgramOut(target, po.Width, po.Height);
            if (System.Windows.Forms.Screen.AllScreens.Length == 1) _programOutWindow?.Activate();
        }
        RefreshGoLiveBtn();
    }

    private void ToggleWallQuick()
    {
        if (_project == null || _render == null) return;
        var wall = _project.Current.Wall;
        var target = DefaultWallTarget();
        var next = new WallPresentation(wall.Enabled && wall.Quadrants, _programOutWindow != null)
            .ToggleMosaic(target >= 0);
        // Activating Wall uses the selected external display when available.
        // Deactivating it keeps an already open output in single-image mode.
        ApplyWallPresentation(next.Mosaic, next.External, target);
        RefreshGoLiveBtn();
        StatusText.Text = next.Mosaic
            ? (_programOutWindow != null ? "Video Wall 2×2 ativo na saída." : "Video Wall 2×2 ativo na prévia. Escolha uma saída em Ajustes.")
            : "Video Wall desligado. Composição única ativa.";
    }

    private void RefreshGoLiveBtn()
    {
        if (GoLiveBtn == null || GoLiveText == null || WallBtn == null || WallBtnText == null) return;
        var live = _programOutWindow != null;
        var wall = _project?.Current.Wall is { Enabled: true, Quadrants: true };
        GoLiveText.Text = live ? "Sair da tela cheia" : "Tela cheia";
        GoLiveBtn.ToolTip = live ? "Fecha a saída dedicada [F11]" : "Abre a saída dedicada na tela selecionada [F11]";
        GoLiveBtn.Style = (Style)FindResource(live ? "SegBtnOn" : "SegBtn");
        WallBtnText.Text = wall ? "Wall 2×2 ligado" : "Wall 2×2 desligado";
        WallBtn.Style = (Style)FindResource(wall ? "SegBtnOn" : "PanelBtn");
        WallBtn.ToolTip = wall ? "Desliga o mosaico e mostra a composição única [W]" : "Liga o mosaico 2×2 [W]";
    }

    private void PanicBtn_Click(object sender, RoutedEventArgs e) => PanicAll();

    private bool _panicActive;

    private void PanicAll()
    {
        // Second press acknowledges: the blackout lifts (live media returns)
        // but the FX kill stays — modules are re-armed individually (G/S...).
        if (_panicActive)
        {
            _panicActive = false;
            if (_render != null) _render.Blackout = false;
            PanicBtn.Background = (Brush)FindResource("Panel");
            if (DeckPanicBtn != null) DeckPanicBtn.Style = (Style)FindResource("SegBtn");
            StatusText.Text = "Status: PANIC reconhecido — saída de volta (FX seguem desligados; G/S religam)";
            return;
        }
        // True emergency blackout: the projector goes dark at once, media
        // included. Project state is untouched; lifting it resumes the show.
        if (_render != null) _render.Blackout = true;
        _shader?.SetEnabled(false);
        _generative?.SetEnabled(false);
        _piano?.SetEnabled(false);
        _cinema?.Pause();
        _advancedOutput?.SetTestCard(false);
        // Panic also drops the editor overlays — a panicked show should not
        // leave mapping wireframes or hint panels over the output.
        if (MappingOverlay.Visibility == Visibility.Visible) ToggleMappingEditor();
        if (AdvancedOutputOverlay.Visibility == Visibility.Visible) CloseAdvancedOutputOverlay();
        _panicActive = true;
        PanicBtn.Background = (Brush)FindResource("Red");
        if (DeckPanicBtn != null) DeckPanicBtn.Style = (Style)FindResource("SegBtnOn");
        _project?.MarkDirty("panic");
        StatusText.Text = "Status: PANIC — saída preta + FX desligados (clique de novo: imagem volta, FX seguem off)";
        _logger?.Warn("[PANIC] blackout on, shader/generative/piano off, cinema paused, test card cleared, editors closed");
    }

    private void VtModeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string mode } || _scenes == null || _project == null) return;
        var found = FindVideoLayer();
        if (found == null) return;
        var (_, data, _) = found.Value;
        _scenes.SetLayerTransport(found.Value.DataIndex, mode, data.InPoint, data.OutPoint, data.Speed);
        _project.MarkDirty("ui-transport");
        _layerSig = "";
    }

    // SET IN/OUT buttons: same action as the I/O keys (mark the loop region at
    // the current playhead), for operators driving with the mouse.
    // AUDIO do transport: liga/desliga a trilha do clipe na mix da composição
    // (VideoAudioBus segue o PositionSeconds — seek/loop/in-out sincronizam).
    private void VtAudioBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null || _project == null) return;
        var found = FindVideoLayer();
        if (found == null)
        {
            StatusText.Text = "Status: sem vídeo para ligar áudio";
            return;
        }
        var (_, data, _) = found.Value;
        data.AudioEnabled = !data.AudioEnabled;
        _project.MarkDirty("ui-layer-audio");
        _layerSig = "";
        RefreshTransport();
        StatusText.Text = data.AudioEnabled
            ? $"Status: áudio do clipe ON — {Path.GetFileName(data.MediaUri)}"
            : "Status: áudio do clipe OFF";
    }

    // EJECT: descarrega o clipe da layer de video ("sair do video") — a
    // layer sobrevive como EMPTY/GEN com rect/shader preservados.
    private void VtEjectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_scenes == null || _project == null) return;
        var found = FindVideoLayer();
        if (found == null) return;
        var name = Path.GetFileName(found.Value.Data.MediaUri);
        if (!_scenes.EjectLayerMedia(found.Value.Layer)) return;
        _layerSig = "";
        RefreshTransport();
        StatusText.Text = $"Status: clipe ejetado — {name} (layer virou EMPTY/GEN)";
    }

    private void VtInOutBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string which } || _scenes == null || _project == null) return;
        var found = FindVideoLayer();
        if (found == null || found.Value.Layer.Source is not IVideoTransport transport)
        {
            StatusText.Text = "Status: sem vídeo com transporte para marcar IN/OUT";
            return;
        }
        var (di, data, _) = found.Value;
        var pos = transport.PositionSeconds;
        if (string.Equals(which, "in", StringComparison.OrdinalIgnoreCase))
        {
            _scenes.SetLayerTransport(di, data.Loop, pos, data.OutPoint, data.Speed);
            StatusText.Text = $"Status: IN marcado em {FmtTc(pos)}";
        }
        else
        {
            _scenes.SetLayerTransport(di, data.Loop, data.InPoint, pos, data.Speed);
            StatusText.Text = $"Status: OUT marcado em {FmtTc(pos)}";
        }
        _project.MarkDirty("ui-transport");
        RefreshTransport();
    }

    private void VtSpeedSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync) return;
        VtSpeedText.Text = $"{e.NewValue:F2}x";
        var found = FindVideoLayer();
        if (found == null || _scenes == null || _project == null) return;
        var (_, data, _) = found.Value;
        _scenes.SetLayerTransport(found.Value.DataIndex, data.Loop, data.InPoint, data.OutPoint, e.NewValue);
        _project.MarkDirty("ui-transport");
    }

    // SYNC do transport: deslocamento A/V manual por layer (schema v26) —
    // o VideoAudioBus le o PCM em posicao + sync_offset.
    private void VtSyncSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync) return;
        VtSyncText.Text = $"{e.NewValue:+0.00;-0.00;0.00}s";
        var found = FindVideoLayer();
        if (found == null || _scenes == null || _project == null) return;
        var (_, data, _) = found.Value;
        data.SyncOffset = Math.Round(e.NewValue, 3);
        _project.MarkDirty("ui-sync-offset");
    }

    // Piano sensitivity (GitHub webcam-piano standard: threshold tuned live to
    // the camera/environment). Slider is LOG scale 0..1 -> threshold
    // 0.002..0.15, so the useful low end gets most of the travel.
    private void PianoThresholdSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _piano == null || _project == null) return;
        var t = 0.002 * Math.Pow(75.0, Math.Clamp(e.NewValue, 0.0, 1.0));
        _piano.Settings.Threshold = t;
        if (PianoThresholdText != null) PianoThresholdText.Text = $"{t:F3}";
        _project.MarkDirty("ui-piano-threshold");
    }

    private static string PianoNoteName(int n)
    {
        string[] names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
        return $"{names[((n % 12) + 12) % 12]}{n / 12 - 1}";
    }

    private void PianoParamSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _piano == null || _project == null) return;
        var s = _piano.Settings;
        var tag = (sender as FrameworkElement)?.Tag as string;
        switch (tag)
        {
            case "decay":
                s.Decay = e.NewValue;
                if (PianoDecayText != null) PianoDecayText.Text = $"{e.NewValue:F2}";
                break;
            case "velocity":
                s.VelocityMult = e.NewValue;
                if (PianoVelocityText != null) PianoVelocityText.Text = $"{e.NewValue:F0}";
                break;
            case "root":
                s.RootNote = (int)Math.Round(e.NewValue);
                if (PianoRootText != null) PianoRootText.Text = $"{s.RootNote} {PianoNoteName(s.RootNote)}";
                break;
            default:
                return;
        }
        _project.MarkDirty("ui-piano-param");
    }

    // Grid square size presets: + bigger squares (fewer pads), - smaller.
    private void PianoGridBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string dir } || _piano == null) return;
        var delta = string.Equals(dir, "plus", StringComparison.OrdinalIgnoreCase) ? 1 : -1;
        if (_piano.CycleGridSize(delta))
        {
            if (PianoGridText != null) PianoGridText.Text = $"{_piano.Settings.GridX}x{_piano.Settings.GridY}";
            StatusText.Text = $"Status: grade do piano {_piano.Settings.GridX}x{_piano.Settings.GridY}";
        }
    }

    private void PianoSixZonesBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_piano == null) return;
        _piano.SetGridSize(3, 2);
        if (PianoGridText != null) PianoGridText.Text = "3x2";
        StatusText.Text = "Status: piano com seis zonas";
    }

    private void PianoScaleBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_piano == null) return;
        if (_piano.CycleScale(1))
        {
            if (PianoScaleBtn != null) PianoScaleBtn.Content = $"ESCALA: {_piano.Settings.Scale}";
            StatusText.Text = $"Status: escala do piano {_piano.Settings.Scale}";
        }
    }

    private void GenModeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string mode } || _generative == null) return;
        if (_generative.Enabled
            && string.Equals(_generative.Mode, mode, StringComparison.OrdinalIgnoreCase))
        {
            _generative.SetEnabled(false);
            StatusText.Text = "Status: generative off";
        }
        else
        {
            _generative.SelectMode(mode);
            StatusText.Text = $"Status: generative {mode}";
        }
    }

    // Estado anterior do toggle "só vídeo" (tecla V / botão SO VIDEO):
    // desligar lembra o que estava ligado; religar restaura exatamente
    // esses módulos — generativo volta ao Settings.Mode persistido e o
    // shader ao arquivo/modo que estava ativo.
    private bool _videoOnlyShaderWasOn;
    private bool _videoOnlyGenWasOn;

    private void ToggleVideoOnly()
    {
        var fxOn = (_shader?.Enabled ?? false) || (_generative?.Enabled ?? false);
        if (fxOn)
        {
            _videoOnlyShaderWasOn = _shader?.Enabled ?? false;
            _videoOnlyGenWasOn = _generative?.Enabled ?? false;
            _shader?.SetEnabled(false);
            _generative?.SetEnabled(false);
            RefreshGenerativePanel();
            SyncVideoOnlyButton();
            StatusText.Text = "Status: só vídeo (shader/generativo desligados — V volta)";
            return;
        }

        if (_videoOnlyShaderWasOn) _shader?.SetEnabled(true);
        // Com os dois ligados o shader cobriria o generativo de qualquer
        // forma — restaura só o shader (era o que aparecia na tela).
        if (_videoOnlyGenWasOn && !_videoOnlyShaderWasOn) _generative?.SetEnabled(true);
        RefreshGenerativePanel();
        SyncVideoOnlyButton();
        var shaderTag = _shader?.Enabled == true ? $"shader:{_shader.ActiveFile ?? "on"}" : null;
        var genTag = _generative?.Enabled == true ? $"gen:{_generative.Mode}" : null;
        var joined = string.Join(" ", new[] { shaderTag, genTag }.Where(s => s != null));
        StatusText.Text = joined.Length > 0
            ? $"Status: vídeo+FX ({joined})"
            : "Status: só vídeo";
    }

    private void VideoOnlyBtn_Click(object sender, RoutedEventArgs e) => ToggleVideoOnly();

    private void SyncVideoOnlyButton()
    {
        var fxOn = _shader?.Enabled == true || _generative?.Enabled == true;
        if (VideoOnlyBtn != null)
        {
            VideoOnlyBtn.Style = (Style)FindResource(fxOn ? "SegBtn" : "SegBtnOn");
            VideoOnlyBtn.ToolTip = fxOn
                ? "Ativar só vídeo: desligar FX globais; clique de novo ou pressione V para restaurar."
                : "Só vídeo ativo: FX globais desligados. Clique para restaurar o FX anterior.";
        }
        if (VideoOnlyMenuItem != null) VideoOnlyMenuItem.IsChecked = !fxOn;
    }

    private void GenParamSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_uiSync || _generative == null || _project == null) return;
        var s = _generative.Settings;
        var tag = (sender as FrameworkElement)?.Tag as string;
        switch (tag)
        {
            case "speed": s.Speed = e.NewValue; GenSpeedVal.Text = $"{e.NewValue:F2}"; break;
            case "scale": s.Scale = e.NewValue; GenScaleVal.Text = $"{e.NewValue:F2}"; break;
            case "trail": s.Trail = e.NewValue; GenTrailVal.Text = $"{e.NewValue:F2}"; break;
            case "seed": s.Seed = (int)Math.Round(e.NewValue); GenSeedVal.Text = s.Seed.ToString(); break;
            case "alpha": s.Alpha = Math.Clamp(e.NewValue, 0, 1); GenAlphaVal.Text = $"{s.Alpha:F2}"; break;
            case "detail": s.Detail = e.NewValue; GenDetailVal.Text = $"{e.NewValue:F2}"; break;
            case "color": s.Color = e.NewValue; GenColorVal.Text = $"{e.NewValue:F2}"; break;
            case "react": s.React = e.NewValue; GenReactVal.Text = $"{e.NewValue:F2}"; break;
            case "symmetry": s.Symmetry = Math.Round(e.NewValue); GenSymVal.Text = $"{(int)s.Symmetry}"; break;
        }
        _project.MarkDirty("ui-generative");
    }

}
