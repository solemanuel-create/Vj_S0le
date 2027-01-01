using System;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 8 — abas contextuais do inspector (I1), menu Dispositivos,
/// ApplyProjectToRuntime e chip de fingerprint. Extraido de
/// MainWindow.xaml.cs sem mudanca de logica (partial class).
/// _inspectorTabLive/_inspectorTabMapping sao compartilhados com
/// MainWindow.Workspaces.cs (partial class — acesso privado vale entre
/// os arquivos da mesma classe).
/// </summary>
public partial class MainWindow
{
    // ---- Menu Dispositivos: abre/foca o painel certo (drivers/hardware/protocolos) ----

    /// <summary>
    /// Abas contextuais do inspector (I1): alternam a visibilidade dos grupos
    /// de paineis sem mover nenhum x:Name — handlers/bindings intactos.
    /// "sistema" = schedule + OSC (automação/protocolos); "saida" = áudio
    /// reativo + monitor + transform + WALL + PROGRAM OUT (tudo de saída).
    /// </summary>
    // Aba lembrada por workspace (LIVE/MAP): trocar de workspace restaura a
    // aba que o operador usava naquele contexto — default "mapa" nos dois.
    private string _inspectorTabLive = "mapa";
    private string _inspectorTabMapping = "mapa";
    private string _activeInspectorTab = "mapa";

    private void ShowInspectorTab(string tab)
    {
        var changed = !string.Equals(_activeInspectorTab, tab, StringComparison.Ordinal);
        _activeInspectorTab = tab;
        var visible = new Dictionary<string, bool>
        {
            ["fontes"] = tab == "fontes",
            ["mapa"] = tab == "mapa",
            ["luz"] = tab == "luz",
            ["schedule"] = tab == "sistema",
            ["sistemaa"] = tab == "sistema",
            ["saida"] = tab == "saida",
        };
        // I6: painéis flutuantes (reparented p/ Window própria) são imunes ao
        // Visibility do inspector — senão a janela abriria em branco ao trocar
        // de aba. _floatElements vive em MainWindow.Float.cs.
        void SetPanelVis(FrameworkElement? p, bool on)
        {
            if (p != null && !_floatElements.Contains(p))
                p.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }
        SetPanelVis(TabPanelFontes, visible["fontes"]);
        SetPanelVis(TabPanelMapa, visible["mapa"]);
        SetPanelVis(TabPanelLuz, visible["luz"]);
        SetPanelVis(TabPanelSchedule, visible["schedule"]);
        SetPanelVis(TabPanelSistemaA, visible["sistemaa"]);
        SetPanelVis(TabPanelSaida, visible["saida"]);

        void Style(Button? b, bool on)
        {
            if (b == null) return;
            b.Style = (Style)FindResource(on ? "SegBtnOn" : "SegBtn");
            System.Windows.Automation.AutomationProperties.SetItemStatus(
                b, on ? "Aba selecionada" : "Aba não selecionada");
        }
        Style(TabFontesBtn, tab == "fontes");
        Style(TabMapaBtn, tab == "mapa");
        Style(TabLuzBtn, tab == "luz");
        Style(TabSistemaBtn, tab == "sistema");
        Style(TabSaidaBtn, tab == "saida");

        // Memoriza a aba por workspace sem reentrar na troca de workspace.
        if (string.Equals(_workspaceMode, "mapping", StringComparison.OrdinalIgnoreCase))
            _inspectorTabMapping = tab;
        else
            _inspectorTabLive = tab;

        // O timer só atualiza a aba visível (e nada em tela cheia); ao abrir
        // uma aba diferente sincronizamos na hora — sem esperar o próximo tick.
        if (changed && !_uiSyncGuards.IsActive(UiSyncArea.Console))
            RefreshConsoleUi();
    }

    /// <summary>Troca LIVE/MAP: o inspector volta para a aba usada naquele
    /// workspace (mapping abre em MAPA por default — é a tarefa do estágio).</summary>
    private void ApplyWorkspaceInspectorTab()
    {
        var mapping = string.Equals(_workspaceMode, "mapping", StringComparison.OrdinalIgnoreCase);
        ShowInspectorTab(mapping ? _inspectorTabMapping : _inspectorTabLive);
    }

    private void InspectorTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tab }) ShowInspectorTab(tab);
    }

    private void OpenInspectorExpander(Expander? exp, string? tab = null)
    {
        if (tab != null) ShowInspectorTab(tab);
        if (exp != null)
        {
            exp.IsExpanded = true;
            exp.BringIntoView();
        }
    }

    private void CfgAudio_Click(object sender, RoutedEventArgs e)
    {
        ShowInspectorTab("saida");
        OpenInspectorExpander(null);
        if (AudioDriverCombo != null) AudioDriverCombo.BringIntoView();
        StatusText.Text = "Status: configuracao de audio / drivers (painel direito)";
    }

    private void CfgCamera_Click(object sender, RoutedEventArgs e)
    {
        ShowInspectorTab("fontes");
        OpenInspectorExpander(null);
        if (CameraRefreshBtn != null) CameraRefreshBtn.BringIntoView();
        StatusText.Text = "Status: camera / sensores (painel direito)";
    }

    private void CfgKinect_Click(object sender, RoutedEventArgs e)
    {
        ShowInspectorTab("fontes");
        OpenInspectorExpander(KinectSectionExp);
        StatusText.Text = "Status: Kinect (painel direito)";
    }

    private void CfgMidi_Click(object sender, RoutedEventArgs e)
    {
        if (!_midiMapOpen) ToggleMidiMap();
        else { MidiMapOverlay.Visibility = Visibility.Visible; }
        StatusText.Text = "Status: MIDI learn/map (Ctrl+M)";
    }

    private void CfgOsc_Click(object sender, RoutedEventArgs e) => OpenInspectorExpander(OscSectionExp, "sistema");
    private void CfgLight_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _lighting == null) { OpenInspectorExpander(LightSectionExp, "luz"); return; }
        try
        {
            var win = new Lighting.LightingConfigWindow(_project, _lighting) { Owner = this };
            win.ShowDialog();
            RefreshLightingPanel();
            StatusText.Text = "Status: configuracao de iluminacao atualizada.";
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Lighting] config window falhou: {ex.Message}");
            OpenInspectorExpander(LightSectionExp, "luz");
        }
    }
    private void CfgProgramOut_Click(object sender, RoutedEventArgs e) => OpenInspectorExpander(ProgramOutSectionExp, "saida");

    private void HelpClose_Click(object sender, RoutedEventArgs e)
    {
        if (HelpOverlay != null) HelpOverlay.Visibility = Visibility.Collapsed;
    }

    private void AboutMenu_Click(object sender, RoutedEventArgs e)
    {
        var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        System.Windows.MessageBox.Show(
            $"Vj_S0le_0 — console VJ audiovisual\n\n" +
            $"WPF / .NET {System.Environment.Version.Major}.{System.Environment.Version.Minor} · OpenGL (SharpGL)\n" +
            $"MIDI · OSC · DMX/Art-Net/sACN · NDI · Kinect\n\n" +
            $"Versão {v?.Major}.{v?.Minor}.{v?.Build}",
            "Sobre o Vj_S0le_0", System.Windows.MessageBoxButton.OK,
            System.Windows.MessageBoxImage.Information);
    }

    /// <summary>Push the project document into the running modules and UI.</summary>
    private void ApplyProjectToRuntime()
    {
        if (_project == null) return;
        // Kinect power first: OFF stops the skeleton bridge and frees cached
        // kinect:* sources BEFORE scenes re-resolve their layers.
        _kinect?.SetEnabled(_project.Current.Kinect.Enabled);
        if (!_project.Current.Kinect.Enabled) _media?.ReleaseKinectSources();
        _scenes?.Reapply();
        _mapping?.Rebuild();
        ApplyWallConfig();
        ApplyProgramOutConfig();
        ApplyOutputTransform();
        _generative?.SetEnabled(_project.Current.Generative.Enabled, markDirty: false);
        SyncOutputTransformUi();
        SyncAudioUi();
        SyncSchedulerUi();
        SyncLightingUi();
        RefreshKinectPanel();
        RefreshConsoleUi();
        RefreshWorkspaceCombo();
        RestoreUiWorkspace();
        RestoreFloatingPanels();
        UpdateProjectFingerprint();
    }

    // Fingerprint cache: Fingerprint() serializa o documento inteiro em JSON +
    // SHA-256. Recalcular a cada tick de 500 ms era puro desperdício de CPU na
    // thread de UI; o hash só muda quando o ProjectModule registra mutação.
    private ProjectDocument? _fpDoc;
    private long _fpRevision = -1;
    private bool _fpDirty;
    private string _fpHash = "--";

    /// <summary>Footer chip: fingerprint (12 hex) + "*" while there are unsaved changes.</summary>
    private void UpdateProjectFingerprint()
    {
        if (ProjectFpText == null) return;
        var doc = _project?.Current;
        if (doc == null)
        {
            _fpDoc = null;
            _fpRevision = -1;
            ProjectFpText.Text = "fp --";
            return;
        }
        var rev = _project!.Revision;
        var dirty = _project.IsDirty;
        var refreshHash = !ReferenceEquals(doc, _fpDoc) || rev != _fpRevision;
        var refreshChip = refreshHash || dirty != _fpDirty;
        if (refreshHash)
        {
            _fpDoc = doc;
            _fpRevision = rev;
            _fpHash = doc.Fingerprint();
        }
        _fpDirty = dirty;
        if (!refreshChip) return;
        ProjectFpText.Text = $"fp {_fpHash}{(dirty ? "*" : "")}";
        ProjectFpText.ToolTip = dirty
            ? "Estado atual (nao salvo). O * some depois de Salvar."
            : "Impressao digital do estado salvo. Igual antes e depois de Abrir = roundtrip identico.";
    }
}
