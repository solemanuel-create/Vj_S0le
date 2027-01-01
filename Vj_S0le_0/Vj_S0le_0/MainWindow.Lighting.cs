using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Vj_S0le_0.Core;
using Vj_S0le_0.Lighting;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 3 — painel // LIGHT (Fase 16): outputs DMX, patches, editor,
/// master/smooth/sens e sync de UI. Extraido de MainWindow.xaml.cs sem
/// mudanca de logica (partial class). Os campos privados de selecao/
/// assinatura deste painel migraram junto — nenhum uso externo existia.
/// </summary>
public partial class MainWindow
{
    // ---------- // LIGHT (Fase 16) ----------

    private int _lightingSelectedOutput = -1;
    private int _lightingSelectedPatch = -1;
    private string _lightingOutputsSignature = "";
    private string _lightingPatchesSignature = "";
    private string _lightingEditorKind = "";

    private LightingSettings? LightingSettingsOrNull => _project?.Current.Lighting;

    private LightingPatch? SelectedLightingPatch()
    {
        var patches = LightingSettingsOrNull?.Patches;
        if (patches == null || _lightingSelectedPatch < 0 || _lightingSelectedPatch >= patches.Count) return null;
        return patches[_lightingSelectedPatch];
    }

    private LightingOutput? SelectedLightingOutput()
    {
        var outputs = LightingSettingsOrNull?.Outputs;
        if (outputs == null || _lightingSelectedOutput < 0 || _lightingSelectedOutput >= outputs.Count) return null;
        return outputs[_lightingSelectedOutput];
    }

    private void LightingBtn_Click(object sender, RoutedEventArgs e)
    {
        var s = LightingSettingsOrNull;
        if (s == null) return;
        s.Enabled = !s.Enabled;
        _project?.MarkDirty("lighting");
        StatusText.Text = $"Status: lighting {(s.Enabled ? "on" : "off")}";
        _lightingOutputsSignature = "";
        _lightingPatchesSignature = "";
        RefreshLightingPanel();
    }

    private void LightingBlackout_Click(object sender, RoutedEventArgs e)
    {
        if (_lighting == null) return;
        _lighting.SetBlackout(!_lighting.Blackout);
        if (LightingBlackoutText != null)
            LightingBlackoutText.Text = _lighting.Blackout ? "LIVE" : "BLACKOUT";
        if (LightingBlackoutBtn != null)
            LightingBlackoutBtn.Style = (Style)FindResource(_lighting.Blackout ? "SegBtnOn" : "PanelBtn");
        StatusText.Text = $"Status: lighting {(_lighting.Blackout ? "BLACKOUT" : "live")}";
    }

    private void LightingMaster_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        var s = LightingSettingsOrNull;
        if (s == null || _uiSyncGuards.IsActive(UiSyncArea.Lighting)) return;
        s.Master = Math.Clamp(e.NewValue, 0.0, 1.0);
        _project?.MarkDirty("lighting");
        if (LightingMasterText != null)
            LightingMasterText.Text = $"{(int)Math.Round(s.Master * 100)}%";
    }

    private void LightingSmooth_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        var s = LightingSettingsOrNull;
        if (s == null || _uiSyncGuards.IsActive(UiSyncArea.Lighting)) return;
        s.Smoothing = Math.Clamp(e.NewValue, 0.0, 0.95);
        _project?.MarkDirty("lighting");
        if (LightingSmoothText != null)
            LightingSmoothText.Text = $"{(int)Math.Round(s.Smoothing * 100)}%";
    }

    private void LightingSens_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        var s = LightingSettingsOrNull;
        if (s == null || _uiSyncGuards.IsActive(UiSyncArea.Lighting)) return;
        s.Sensitivity = Math.Clamp(e.NewValue, 0.0, 4.0);
        _project?.MarkDirty("lighting");
        if (LightingSensText != null)
            LightingSensText.Text = $"{(int)Math.Round(s.Sensitivity * 100)}%";
    }

    private void LightingOutputAdd_Click(object sender, RoutedEventArgs e)
    {
        var s = LightingSettingsOrNull;
        if (s == null) return;
        s.Outputs ??= new List<LightingOutput>();
        s.Outputs.Add(new LightingOutput
        {
            Protocol = "artnet", Enabled = true, Target = "",
            SourceUniverse = 0, Address = 0, Multicast = false, Fps = 40
        });
        _lightingSelectedOutput = s.Outputs.Count - 1;
        _lightingEditorKind = "out";
        _project?.MarkDirty("lighting");
        _lightingOutputsSignature = "";
        RefreshLightingPanel();
    }

    private void LightingPatchAdd_Click(object sender, RoutedEventArgs e)
    {
        var s = LightingSettingsOrNull;
        if (s == null) return;
        s.Patches ??= new List<LightingPatch>();
        s.Patches.Add(new LightingPatch
        {
            Enabled = true, Universe = 0, Channel = 1, Source = "const",
            InMin = 0, InMax = 1, OutMin = 0, OutMax = 255, Value = 0.5, Label = ""
        });
        _lightingSelectedPatch = s.Patches.Count - 1;
        _lightingEditorKind = "patch";
        _project?.MarkDirty("lighting");
        _lightingPatchesSignature = "";
        RefreshLightingPanel();
    }

    private void LightingRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag })
        {
            var parts = tag.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[1], out var idx)) return;
            if (parts[0] == "out") { _lightingSelectedOutput = idx; _lightingEditorKind = "out"; }
            else { _lightingSelectedPatch = idx; _lightingEditorKind = "patch"; }
            RefreshLightingPanel();
        }
    }

    private void LightingDelete_Click(object sender, RoutedEventArgs e)
    {
        var s = LightingSettingsOrNull;
        if (s == null || sender is not FrameworkElement { Tag: string tag }) return;
        var parts = tag.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[1], out var idx)) return;
        if (parts[0] == "out" && idx >= 0 && idx < (s.Outputs?.Count ?? 0))
        {
            s.Outputs!.RemoveAt(idx);
            if (_lightingSelectedOutput >= s.Outputs.Count) _lightingSelectedOutput = s.Outputs.Count - 1;
            _lightingOutputsSignature = "";
        }
        else if (parts[0] == "patch" && idx >= 0 && idx < (s.Patches?.Count ?? 0))
        {
            s.Patches!.RemoveAt(idx);
            if (_lightingSelectedPatch >= s.Patches.Count) _lightingSelectedPatch = s.Patches.Count - 1;
            _lightingPatchesSignature = "";
        }
        _project?.MarkDirty("lighting");
        RefreshLightingPanel();
    }

    private static bool ParseNum(string? text, out double value)
        => double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private void LightingOutProto_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiSyncGuards.IsActive(UiSyncArea.Lighting)) return;
        var output = SelectedLightingOutput();
        if (output == null || LightingOutProtoCombo?.SelectedItem is not ComboBoxItem ci) return;
        var proto = ci.Tag as string ?? "artnet";
        if (!string.Equals(output.Protocol, proto, StringComparison.OrdinalIgnoreCase))
        {
            output.Protocol = proto;
            _project?.MarkDirty("lighting");
            _lightingOutputsSignature = "";
            RefreshLightingPanel();
        }
    }

    private void LightingOutTarget_Commit(object sender, RoutedEventArgs e)
    {
        var output = SelectedLightingOutput();
        if (output == null || LightingOutTargetBox?.Text is not { } text) return;
        if (output.Target != text) { output.Target = text.Trim(); _project?.MarkDirty("lighting"); }
    }

    private void LightingOutAddr_Commit(object sender, RoutedEventArgs e)
    {
        var output = SelectedLightingOutput();
        if (output == null || LightingOutAddrBox?.Text is not { } text) return;
        if (ParseNum(text, out var v))
        {
            var max = output.Protocol == "sacn" ? Lighting.DmxProtocol.SacnMaxUniverse : Lighting.DmxProtocol.ArtNetMaxAddress;
            var min = output.Protocol == "sacn" ? 1 : 0;
            var iv = (int)Math.Clamp(Math.Round(v), min, max);
            if (output.Address != iv) { output.Address = iv; _project?.MarkDirty("lighting"); }
        }
        else StatusText.Text = "Status: lighting address invalido";
    }

    private void LightingOutSrcUni_Commit(object sender, RoutedEventArgs e)
    {
        var output = SelectedLightingOutput();
        if (output == null || LightingOutSrcUniBox?.Text is not { } text) return;
        if (ParseNum(text, out var v))
        {
            var iv = (int)Math.Clamp(Math.Round(v), 0, Lighting.DmxProtocol.MaxAppUniverses - 1);
            if (output.SourceUniverse != iv) { output.SourceUniverse = iv; _project?.MarkDirty("lighting"); }
        }
    }

    private void LightingOutFps_Commit(object sender, RoutedEventArgs e)
    {
        var output = SelectedLightingOutput();
        if (output == null || LightingOutFpsBox?.Text is not { } text) return;
        if (ParseNum(text, out var v))
        {
            var fv = Math.Clamp(v, 1.0, 60.0);
            if (Math.Abs(output.Fps - fv) > 0.001) { output.Fps = fv; _project?.MarkDirty("lighting"); }
        }
    }

    private void LightingOutMcast_Changed(object sender, RoutedEventArgs e)
    {
        if (_uiSyncGuards.IsActive(UiSyncArea.Lighting)) return;
        var output = SelectedLightingOutput();
        if (output == null || LightingOutMcastBox == null) return;
        if (output.Multicast != LightingOutMcastBox.IsChecked == true)
        {
            output.Multicast = LightingOutMcastBox.IsChecked == true;
            _project?.MarkDirty("lighting");
        }
    }

    private void LightingPatchSrc_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_uiSyncGuards.IsActive(UiSyncArea.Lighting)) return;
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchSrcCombo?.SelectedItem is not ComboBoxItem ci) return;
        var src = ci.Tag as string ?? "const";
        if (!string.Equals(patch.Source, src, StringComparison.OrdinalIgnoreCase))
        {
            patch.Source = src;
            _project?.MarkDirty("lighting");
            _lightingPatchesSignature = "";
            RefreshLightingPanel();
        }
    }

    private void LightingPatchCh_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchChBox?.Text is not { } text) return;
        if (ParseNum(text, out var v))
        {
            var iv = (int)Math.Clamp(Math.Round(v), 1, Lighting.DmxProtocol.UniverseSize);
            if (patch.Channel != iv) { patch.Channel = iv; _project?.MarkDirty("lighting"); }
        }
    }

    private void LightingPatchValue_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchValueBox?.Text is not { } text) return;
        if (ParseNum(text, out var v))
        {
            var fv = Math.Clamp(v, 0.0, 1.0);
            if (Math.Abs(patch.Value - fv) > 0.0001) { patch.Value = fv; _project?.MarkDirty("lighting"); }
        }
    }

    private void LightingPatchLabel_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchLabelBox?.Text is not { } text) return;
        if (patch.Label != text) { patch.Label = text; _project?.MarkDirty("lighting"); }
    }

    private void LightingPatchInMin_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchInMinBox?.Text is not { } text || !ParseNum(text, out var v)) return;
        patch.InMin = v; _project?.MarkDirty("lighting");
    }

    private void LightingPatchInMax_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchInMaxBox?.Text is not { } text || !ParseNum(text, out var v)) return;
        patch.InMax = v; _project?.MarkDirty("lighting");
    }

    private void LightingPatchOutMin_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchOutMinBox?.Text is not { } text || !ParseNum(text, out var v)) return;
        patch.OutMin = Math.Clamp(v, 0, 255); _project?.MarkDirty("lighting");
    }

    private void LightingPatchOutMax_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchOutMaxBox?.Text is not { } text || !ParseNum(text, out var v)) return;
        patch.OutMax = Math.Clamp(v, 0, 255); _project?.MarkDirty("lighting");
    }

    private void LightingPatchUni_Commit(object sender, RoutedEventArgs e)
    {
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchUniBox?.Text is not { } text) return;
        if (ParseNum(text, out var v))
        {
            var iv = (int)Math.Clamp(Math.Round(v), 0, Lighting.DmxProtocol.MaxAppUniverses - 1);
            if (patch.Universe != iv) { patch.Universe = iv; _project?.MarkDirty("lighting"); }
        }
    }

    private void LightingPatchEnabled_Changed(object sender, RoutedEventArgs e)
    {
        if (_uiSyncGuards.IsActive(UiSyncArea.Lighting)) return;
        var patch = SelectedLightingPatch();
        if (patch == null || LightingPatchEnabledBox == null) return;
        patch.Enabled = LightingPatchEnabledBox.IsChecked == true;
        _project?.MarkDirty("lighting");
    }

    private void LightingEditor_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter)
            (sender as UIElement)?.MoveFocus(new System.Windows.Input.TraversalRequest(System.Windows.Input.FocusNavigationDirection.Next));
    }

    private void SyncLightingEditor(LightingPatch? patch, LightingOutput? output, string kind)
    {
        using (_uiSyncGuards.Begin(UiSyncArea.Lighting))
        {
            if (LightingPatchEditorPanel != null)
                LightingPatchEditorPanel.Visibility = kind == "patch" && patch != null ? Visibility.Visible : Visibility.Collapsed;
            if (LightingOutEditorPanel != null)
                LightingOutEditorPanel.Visibility = kind == "out" && output != null ? Visibility.Visible : Visibility.Collapsed;
            if (patch != null && kind == "patch")
            {
                if (LightingPatchChBox != null) LightingPatchChBox.Text = patch.Channel.ToString(CultureInfo.InvariantCulture);
                if (LightingPatchValueBox != null) LightingPatchValueBox.Text = patch.Value.ToString("0.###", CultureInfo.InvariantCulture);
                if (LightingPatchLabelBox != null) LightingPatchLabelBox.Text = patch.Label ?? "";
                if (LightingPatchInMinBox != null) LightingPatchInMinBox.Text = patch.InMin.ToString("0.###", CultureInfo.InvariantCulture);
                if (LightingPatchInMaxBox != null) LightingPatchInMaxBox.Text = patch.InMax.ToString("0.###", CultureInfo.InvariantCulture);
                if (LightingPatchOutMinBox != null) LightingPatchOutMinBox.Text = patch.OutMin.ToString("0.#", CultureInfo.InvariantCulture);
                if (LightingPatchOutMaxBox != null) LightingPatchOutMaxBox.Text = patch.OutMax.ToString("0.#", CultureInfo.InvariantCulture);
                if (LightingPatchUniBox != null) LightingPatchUniBox.Text = patch.Universe.ToString(CultureInfo.InvariantCulture);
                if (LightingPatchEnabledBox != null) LightingPatchEnabledBox.IsChecked = patch.Enabled;
                if (LightingPatchSrcCombo != null)
                    foreach (var ci in LightingPatchSrcCombo.Items.OfType<ComboBoxItem>())
                        ci.IsSelected = string.Equals(ci.Tag as string, patch.Source, StringComparison.OrdinalIgnoreCase);
                if (LightingPatchValueBox != null)
                    LightingPatchValueBox.IsEnabled = (patch.Source ?? "") is "const" or "manual";
            }
            if (output != null && kind == "out")
            {
                if (LightingOutTargetBox != null) LightingOutTargetBox.Text = output.Target ?? "";
                if (LightingOutAddrBox != null) LightingOutAddrBox.Text = output.Address.ToString(CultureInfo.InvariantCulture);
                if (LightingOutSrcUniBox != null) LightingOutSrcUniBox.Text = output.SourceUniverse.ToString(CultureInfo.InvariantCulture);
                if (LightingOutFpsBox != null) LightingOutFpsBox.Text = output.Fps.ToString("0.#", CultureInfo.InvariantCulture);
                if (LightingOutMcastBox != null) LightingOutMcastBox.IsChecked = output.Multicast;
                if (LightingOutMcastBox != null) LightingOutMcastBox.IsEnabled = output.Protocol == "sacn";
                if (LightingOutProtoCombo != null)
                    foreach (var ci in LightingOutProtoCombo.Items.OfType<ComboBoxItem>())
                        ci.IsSelected = string.Equals(ci.Tag as string, output.Protocol, StringComparison.OrdinalIgnoreCase);
                if (LightingOutAddrBox != null)
                    LightingOutAddrBox.ToolTip = output.Protocol == "sacn"
                        ? "Universe sACN 1-63999"
                        : output.Protocol == "serial" ? "(serial não usa address)" : "Port-Address Art-Net 0-32767 (net<<8|subnet<<4|uni)";
            }
        }
    }

    private void RefreshLightingPanel()
    {
        var s = LightingSettingsOrNull;
        if (s == null || LightingOutputsPanel == null) return;
        s.Outputs ??= new List<LightingOutput>();
        s.Patches ??= new List<LightingPatch>();
        s.PixelMaps ??= new List<LightingPixelMap>();
        var outputs = s.Outputs;
        var patches = s.Patches;

        if (LightingBtn != null)
        {
            LightingBtn.Style = (Style)FindResource(s.Enabled ? "SegBtnOn" : "SegBtn");
            if (LightingBtnText != null) LightingBtnText.Text = s.Enabled ? "ON" : "OFF";
        }
        if (LightingBlackoutBtn != null && LightingBlackoutText != null && _lighting != null)
        {
            LightingBlackoutBtn.Style = (Style)FindResource(_lighting.Blackout ? "SegBtnOn" : "PanelBtn");
            LightingBlackoutText.Text = _lighting.Blackout ? "LIVE" : "BLACKOUT";
        }
        if (LightingMasterSlider != null && !_uiSyncGuards.IsActive(UiSyncArea.Lighting))
        {
            using (_uiSyncGuards.Begin(UiSyncArea.Lighting))
                LightingMasterSlider.Value = Math.Clamp(s.Master, 0.0, 1.0);
            if (LightingMasterText != null) LightingMasterText.Text = $"{(int)Math.Round(s.Master * 100)}%";
        }
        if (LightingSmoothSlider != null && !_uiSyncGuards.IsActive(UiSyncArea.Lighting))
        {
            using (_uiSyncGuards.Begin(UiSyncArea.Lighting))
                LightingSmoothSlider.Value = Math.Clamp(s.Smoothing, 0.0, 0.95);
            if (LightingSmoothText != null) LightingSmoothText.Text = $"{(int)Math.Round(s.Smoothing * 100)}%";
        }
        if (LightingSensSlider != null && !_uiSyncGuards.IsActive(UiSyncArea.Lighting))
        {
            using (_uiSyncGuards.Begin(UiSyncArea.Lighting))
                LightingSensSlider.Value = Math.Clamp(s.Sensitivity, 0.0, 4.0);
            if (LightingSensText != null) LightingSensText.Text = $"{(int)Math.Round(s.Sensitivity * 100)}%";
        }

        var outSig = string.Join("|", outputs.Select(o => $"{o.Protocol};{o.Enabled};{o.Target};{o.SourceUniverse};{o.Address};{o.Multicast};{o.Fps}"));
        if (outSig != _lightingOutputsSignature)
        {
            _lightingOutputsSignature = outSig;
            LightingOutputsPanel.Children.Clear();
            for (var i = 0; i < outputs.Count; i++)
            {
                var output = outputs[i];
                var idx = i;
                var dock = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                var del = new Button
                {
                    Content = "×", FontSize = 12, Padding = new Thickness(4, 0, 4, 0),
                    Tag = $"out:{idx}", Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = "Remove esta saída DMX"
                };
                del.Style = (Style)FindResource("PanelBtn");
                del.Click += LightingDelete_Click;
                DockPanel.SetDock(del, Dock.Right);
                dock.Children.Add(del);
                var txt = new TextBlock
                {
                    Text = $"{output.Protocol}  {(output.Enabled ? "" : "off ")}{(string.IsNullOrWhiteSpace(output.Target) ? "(broadcast/auto)" : output.Target)}  addr={output.Address}  uni={output.SourceUniverse}  {output.Fps:0}Hz",
                    FontSize = 12,
                    Foreground = (Brush)FindResource("Muted"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                dock.Children.Add(txt);
                var row = new Border
                {
                    Child = dock,
                    Padding = new Thickness(4, 2, 4, 2),
                    CornerRadius = new CornerRadius(2),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Tag = $"out:{idx}"
                };
                row.Background = (Brush)FindResource("Raised");
                row.MouseLeftButtonUp += (_, ev) => { if (ev.ClickCount == 1) LightingRow_Click(row, ev); };
                LightingOutputsPanel.Children.Add(row);
            }
        }

        var patchSig = string.Join("|", patches.Select(p => $"{p.Enabled};{p.Universe};{p.Channel};{p.Source};{p.InMin};{p.InMax};{p.OutMin};{p.OutMax};{p.Value};{p.Label}"));
        if (patchSig != _lightingPatchesSignature)
        {
            _lightingPatchesSignature = patchSig;
            LightingPatchesPanel.Children.Clear();
            for (var i = 0; i < patches.Count; i++)
            {
                var patch = patches[i];
                var idx = i;
                var dock = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                var del = new Button
                {
                    Content = "×", FontSize = 12, Padding = new Thickness(4, 0, 4, 0),
                    Tag = $"patch:{idx}", Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = "Remove este patch DMX"
                };
                del.Style = (Style)FindResource("PanelBtn");
                del.Click += LightingDelete_Click;
                DockPanel.SetDock(del, Dock.Right);
                dock.Children.Add(del);
                var txt = new TextBlock
                {
                    Text = $"u{patch.Universe} ch{patch.Channel}  {patch.Source}  → {patch.OutMin:0}-{patch.OutMax:0}  {patch.Label}",
                    FontSize = 12,
                    Foreground = (Brush)FindResource("Muted"),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                dock.Children.Add(txt);
                var row = new Border
                {
                    Child = dock,
                    Padding = new Thickness(4, 2, 4, 2),
                    CornerRadius = new CornerRadius(2),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Tag = $"patch:{idx}"
                };
                row.Background = (Brush)FindResource("Raised");
                row.MouseLeftButtonUp += (_, ev) => { if (ev.ClickCount == 1) LightingRow_Click(row, ev); };
                LightingPatchesPanel.Children.Add(row);
            }
        }

        // Selection highlight + editor sync.
        for (var i = 0; i < LightingOutputsPanel.Children.Count; i++)
            if (LightingOutputsPanel.Children[i] is Border b && b.Tag is string t && t.StartsWith("out:"))
            {
                var bi = int.Parse(t.AsSpan(4));
                b.Background = (Brush)FindResource(bi == _lightingSelectedOutput ? "AccDim" : "Raised");
            }
        for (var i = 0; i < LightingPatchesPanel.Children.Count; i++)
            if (LightingPatchesPanel.Children[i] is Border b && b.Tag is string t && t.StartsWith("patch:"))
            {
                var bi = int.Parse(t.AsSpan(6));
                var patch = bi >= 0 && bi < patches.Count ? patches[bi] : null;
                b.Opacity = patch is { Enabled: false } ? 0.45 : 1.0;
                b.Background = (Brush)FindResource(bi == _lightingSelectedPatch ? "AccDim" : "Raised");
            }

        var selPatch = SelectedLightingPatch();
        var selOut = SelectedLightingOutput();
        if (selPatch == null && patches.Count > 0 && _lightingSelectedPatch < 0) _lightingSelectedPatch = 0;
        if (selOut == null && outputs.Count > 0 && _lightingSelectedOutput < 0) _lightingSelectedOutput = 0;
        selPatch = SelectedLightingPatch();
        selOut = SelectedLightingOutput();
        SyncLightingEditor(selPatch, selOut, _lightingEditorKind);

        if (LightingInfoText != null)
        {
            LightingInfoText.Text = s.Enabled
                ? $"on · {outputs.Count} out · {patches.Count} patches · {_lighting?.FramesSent ?? 0} pkt"
                : "off";
            AutoExpandSectionOnce(LightSectionExp, s.Enabled, "light");
        }
        if (LightingStatusText != null)
        {
            var mapInfo = s.PixelMaps.Count > 0
                ? $" · {s.PixelMaps.Count} pixel map(s) ({string.Join(", ", s.PixelMaps.Select(m => $"{m.Width}x{m.Height}@{m.Fps:0}Hz"))})"
                : "";
            LightingStatusText.Text = _lighting?.Health == ModuleHealth.Degraded
                ? $"degraded: {_lighting.LastError}{mapInfo}"
                : $"artnet UDP {Lighting.DmxProtocol.ArtNetPort} · sacn UDP {Lighting.DmxProtocol.SacnPort} · ~40Hz{mapInfo}";
        }
    }

    private void SyncLightingUi()
    {
        RefreshLightingPanel();
        if (LightingBlackoutBtn != null && LightingBlackoutText != null && _lighting != null)
        {
            LightingBlackoutBtn.Style = (Style)FindResource(_lighting.Blackout ? "SegBtnOn" : "PanelBtn");
            LightingBlackoutText.Text = _lighting.Blackout ? "LIVE" : "BLACKOUT";
        }
    }
}
