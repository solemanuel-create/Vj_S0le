using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 1 — workspace de console (AO VIVO/MAP) + workspaces de layout
/// (I5, schema v24). Extraido de MainWindow.xaml.cs sem mudanca de logica:
/// partial class compartilha campos/handlers; dependencias externas
/// (ToggleAdvancedOutputOverlay, RefreshMappingContext, RefreshDualMonitors,
/// ApplyWorkspaceInspectorTab, FindResource) permanecem no arquivo principal.
/// </summary>
public partial class MainWindow
{
    private System.Windows.Controls.Panel? _layerMatrixOriginalParent;
    private int _layerMatrixOriginalIndex = -1;
    private bool _liveClipGridView;

    private void LiveDeckView_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string view })
            SetLiveDeckView(string.Equals(view, "grid", StringComparison.OrdinalIgnoreCase));
    }

    private void SetLiveDeckView(bool showGrid)
    {
        if (_liveClipGridView == showGrid || LayerMatrixSection == null) return;
        if (showGrid)
        {
            if (LayerMatrixSection.Parent is System.Windows.Controls.Panel currentParent)
            {
                _layerMatrixOriginalParent = currentParent;
                _layerMatrixOriginalIndex = currentParent.Children.IndexOf(LayerMatrixSection);
                currentParent.Children.Remove(LayerMatrixSection);
            }
            LiveClipGridHost.Children.Add(LayerMatrixSection);
            SceneListScroller.Visibility = Visibility.Collapsed;
            LiveClipGridScroller.Visibility = Visibility.Visible;
            SceneListViewBtn.Style = (Style)FindResource("SegBtn");
            ClipGridViewBtn.Style = (Style)FindResource("SegBtnOn");
            StatusText.Text = "Status: Clip Grid — linhas = layers, colunas = cenas";
        }
        else
        {
            if (LayerMatrixSection.Parent is System.Windows.Controls.Panel currentParent)
                currentParent.Children.Remove(LayerMatrixSection);
            if (_layerMatrixOriginalParent != null)
            {
                var index = Math.Clamp(_layerMatrixOriginalIndex, 0, _layerMatrixOriginalParent.Children.Count);
                _layerMatrixOriginalParent.Children.Insert(index, LayerMatrixSection);
            }
            SceneListScroller.Visibility = Visibility.Visible;
            LiveClipGridScroller.Visibility = Visibility.Collapsed;
            SceneListViewBtn.Style = (Style)FindResource("SegBtnOn");
            ClipGridViewBtn.Style = (Style)FindResource("SegBtn");
            StatusText.Text = "Status: lista de cenas/colunas";
        }
        _liveClipGridView = showGrid;
    }

    private void WorkspaceModeBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string mode }) return;
        SetWorkspaceMode(mode);
    }

    private void SetWorkspaceMode(string mode)
    {
        _workspaceMode = string.Equals(mode, "mapping", StringComparison.OrdinalIgnoreCase)
            ? "mapping"
            : "live";
        if (_workspaceMode == "mapping")
        {
            ToggleAdvancedOutputOverlay(true);
            StatusText.Text = "Status: Mapping Stage ativo";
        }
        else
        {
            ToggleAdvancedOutputOverlay(false);
            StatusText.Text = "Status: Live Output ativo";
        }
        RefreshWorkspaceMode();
        ApplyWorkspaceInspectorTab();
        RefreshMappingContext();
    }

    // ================= I5 — Workspaces de layout (schema v24) =================
    // Presets embutidos + arranjos salvos em project.ui.workspaces. O arranjo
    // captura: modo console (live/mapping), aba do inspector por modo e o
    // IsExpanded de cada Expander nomeado do inspector.

    private bool _workspaceUiSyncing;

    private static readonly string[] WorkspaceTabNames = { "fontes", "mapa", "luz", "sistema", "saida" };

    private static string ValidWorkspaceTab(string? tab)
        => tab is not null && WorkspaceTabNames.Contains(tab) ? tab : "mapa";

    /// <summary>Expanders persistidos por workspace: chave estável → controle.</summary>
    private IEnumerable<(string Key, Expander? Exp)> WorkspaceExpanders()
    {
        yield return ("ndi", NdiSectionExp);
        yield return ("kinect", KinectSectionExp);
        yield return ("schedule", ScheduleSectionExp);
        yield return ("light", LightSectionExp);
        yield return ("osc", OscSectionExp);
        yield return ("wall", WallSectionExp);
        yield return ("program_out", ProgramOutSectionExp);
        yield return ("color_correct", ColorCorrectExp);
        yield return ("audio_monitor", AudioMonitorExp);
        yield return ("out_transform", OutTransformExp);
        yield return ("piano", PianoSectionExp);
    }

    /// <summary>Presets embutidos (não persistem — são o "factory layout" do I5).</summary>
    private static UiWorkspaceData BuiltInWorkspace(string key)
    {
        var ws = new UiWorkspaceData();
        switch (key)
        {
            case "setup":
                ws.Name = "SETUP"; ws.Mode = "live"; ws.TabLive = "fontes";
                ws.Expanders["ndi"] = true; ws.Expanders["kinect"] = true;
                break;
            case "mix":
                ws.Name = "MIX"; ws.Mode = "live"; ws.TabLive = "saida";
                ws.Expanders["audio_monitor"] = true;
                break;
            case "minimal":
                ws.Name = "MINIMAL"; ws.Mode = "mapping"; ws.TabLive = "mapa"; ws.TabMapping = "mapa";
                break;
            default:
                ws.Name = "PERFORMANCE"; ws.Mode = "live"; ws.TabLive = "mapa"; ws.TabMapping = "mapa";
                ws.ClipGrid = true;
                break;
        }
        return ws;
    }

    private UiWorkspaceData? FindWorkspace(string? name)
    {
        if (string.IsNullOrEmpty(name) || _project == null) return null;
        var saved = (_project.Current.Ui ??= new UiSettings()).Workspaces.FirstOrDefault(ws =>
            string.Equals(ws.Name, name, StringComparison.OrdinalIgnoreCase));
        if (saved != null) return saved;
        foreach (var key in new[] { "performance", "setup", "mix", "minimal" })
        {
            var builtIn = BuiltInWorkspace(key);
            if (string.Equals(builtIn.Name, name, StringComparison.OrdinalIgnoreCase)) return builtIn;
        }
        return null;
    }

    private UiWorkspaceData CaptureWorkspace(string name)
    {
        var ws = new UiWorkspaceData
        {
            Name = name,
            Mode = _workspaceMode,
            TabLive = _inspectorTabLive,
            TabMapping = _inspectorTabMapping,
            ClipGrid = _liveClipGridView,
        };
        foreach (var (key, exp) in WorkspaceExpanders())
            if (exp != null) ws.Expanders[key] = exp.IsExpanded;
        return ws;
    }

    private void ApplyWorkspaceLayout(UiWorkspaceData ws, bool persistActive)
    {
        _workspaceUiSyncing = true;
        try
        {
            SetWorkspaceMode(ws.Mode);
            _inspectorTabLive = ValidWorkspaceTab(ws.TabLive);
            _inspectorTabMapping = ValidWorkspaceTab(ws.TabMapping);
            ApplyWorkspaceInspectorTab();
            SetLiveDeckView(ws.ClipGrid);
            foreach (var (key, exp) in WorkspaceExpanders())
                if (exp != null) exp.IsExpanded = ws.Expanders.TryGetValue(key, out var open) && open;
            if (persistActive && _project != null)
            {
                (_project.Current.Ui ??= new UiSettings()).ActiveWorkspace = ws.Name;
                _project.MarkDirty("ui workspace");
            }
        }
        finally
        {
            _workspaceUiSyncing = false;
        }
        RefreshWorkspaceCombo();
        StatusText.Text = $"Status: layout '{ws.Name}' aplicado";
    }

    private void RefreshWorkspaceCombo()
    {
        if (WorkspaceCombo == null || _project == null) return;
        var active = (_project.Current.Ui ??= new UiSettings()).ActiveWorkspace;
        _workspaceUiSyncing = true;
        try
        {
            WorkspaceCombo.Items.Clear();
            foreach (var key in new[] { "performance", "setup", "mix", "minimal" })
            {
                var builtIn = BuiltInWorkspace(key);
                WorkspaceCombo.Items.Add(new ComboBoxItem { Content = builtIn.Name, Tag = builtIn.Name });
            }
            foreach (var ws in _project.Current.Ui.Workspaces)
                WorkspaceCombo.Items.Add(new ComboBoxItem { Content = ws.Name, Tag = ws.Name });
            foreach (ComboBoxItem item in WorkspaceCombo.Items)
            {
                if (string.Equals(item.Tag as string, active, StringComparison.OrdinalIgnoreCase))
                {
                    WorkspaceCombo.SelectedItem = item;
                    break;
                }
            }
        }
        finally
        {
            _workspaceUiSyncing = false;
        }
    }

    private void WorkspaceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_workspaceUiSyncing || WorkspaceCombo?.SelectedItem is not ComboBoxItem item) return;
        var ws = FindWorkspace(item.Tag as string);
        if (ws != null) ApplyWorkspaceLayout(ws, persistActive: true);
    }

    private void WorkspaceSaveBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        var ui = _project.Current.Ui ??= new UiSettings();
        var selected = WorkspaceCombo?.SelectedItem as ComboBoxItem;
        var existing = ui.Workspaces.FirstOrDefault(ws =>
            string.Equals(ws.Name, selected?.Tag as string, StringComparison.OrdinalIgnoreCase));
        var name = existing?.Name ?? NextWorkspaceName(ui.Workspaces);
        var ws = CaptureWorkspace(name);
        if (existing != null) ui.Workspaces.Remove(existing);
        ui.Workspaces.Add(ws);
        _project.MarkDirty("ui workspace save");
        ApplyWorkspaceLayout(ws, persistActive: true);
        StatusText.Text = $"Status: layout '{name}' salvo no projeto";
    }

    private static string NextWorkspaceName(IEnumerable<UiWorkspaceData> workspaces)
    {
        var names = new HashSet<string>(workspaces.Select(ws => ws.Name), StringComparer.OrdinalIgnoreCase);
        for (var i = 1; ; i++)
        {
            var candidate = $"WS{i}";
            if (!names.Contains(candidate)) return candidate;
        }
    }

    private void WorkspaceDeleteBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        var ui = _project.Current.Ui ??= new UiSettings();
        var selected = WorkspaceCombo?.SelectedItem as ComboBoxItem;
        var ws = ui.Workspaces.FirstOrDefault(w =>
            string.Equals(w.Name, selected?.Tag as string, StringComparison.OrdinalIgnoreCase));
        if (ws == null)
        {
            StatusText.Text = "Status: só workspaces salvos podem ser removidos (presets são fixos)";
            return;
        }
        ui.Workspaces.Remove(ws);
        if (string.Equals(ui.ActiveWorkspace, ws.Name, StringComparison.OrdinalIgnoreCase))
            ui.ActiveWorkspace = null;
        _project.MarkDirty("ui workspace delete");
        RefreshWorkspaceCombo();
        StatusText.Text = $"Status: layout '{ws.Name}' removido";
    }

    /// <summary>Reaplica o workspace salvo ao abrir/carregar o projeto.</summary>
    private void RestoreUiWorkspace()
    {
        if (_project == null || WorkspaceCombo == null) return;
        var ws = FindWorkspace((_project.Current.Ui ??= new UiSettings()).ActiveWorkspace);
        if (ws != null) ApplyWorkspaceLayout(ws, persistActive: false);
        else ApplyWorkspaceLayout(BuiltInWorkspace("performance"), persistActive: false);
    }

    private void RefreshWorkspaceMode()
    {
        var mapping = string.Equals(_workspaceMode, "mapping", StringComparison.OrdinalIgnoreCase);
        if (LiveWorkspaceBtn == null || MappingWorkspaceBtn == null) return;
        LiveWorkspaceBtn.Style = (Style)FindResource(mapping ? "SegBtn" : "SegBtnOn");
        MappingWorkspaceBtn.Style = (Style)FindResource(mapping ? "SegBtnOn" : "SegBtn");
        if (WorkspaceModeText != null)
            WorkspaceModeText.Text = mapping ? "MAPPING STAGE" : "COMPOSITION / PROGRAMA";
        if (OutInfoText != null)
            OutInfoText.Text = mapping
                ? "source → slice → mesh → output"
                : "O QUE VAI À SAÍDA";
        RefreshDualMonitors();
    }
}
