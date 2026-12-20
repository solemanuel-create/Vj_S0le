using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 5 — painel TRACKING (Fase 14): fonte, MIDI, smoothing e
/// SyncTrackingUi/RefreshTrackingPanel. Extraido de MainWindow.xaml.cs sem
/// mudanca de logica (partial class). _syncingTrackingUi migrou junto.
/// </summary>
public partial class MainWindow
{
    // ---- TRACKING (Fase 14) -------------------------------------------------

    private bool _syncingTrackingUi;

    private void TrackingBtn_Click(object sender, RoutedEventArgs e)
    {
        var t = _tracking;
        if (t == null) return;
        t.Settings.Enabled = !t.Settings.Enabled;
        _project?.MarkDirty("tracking");
        StatusText.Text = $"Status: tracking {(t.Settings.Enabled ? "on" : "off")} ({t.Source})";
        RefreshTrackingPanel();
    }

    private void TrackingSource_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingTrackingUi || _tracking == null || TrackingSourceCombo.SelectedItem is not ComboBoxItem item) return;
        var src = item.Tag as string ?? "kinect_skeleton";
        if (string.Equals(_tracking.Settings.Source, src, StringComparison.OrdinalIgnoreCase)) return;
        _tracking.Settings.Source = src;
        _tracking.RetargetCamera(null);
        // hand_osc depende do listener OSC (porta in) — liga o módulo se
        // estiver off para o sidecar já ter para onde enviar.
        if (src == "hand_osc" && _osc != null && !_osc.Settings.Enabled)
        {
            _osc.Settings.Enabled = true;
            _osc.RestartReceiver();
            StatusText.Text = "Status: hand tracking precisa de OSC — módulo OSC ligado";
        }
        _project?.MarkDirty("tracking");
        RefreshTrackingPanel();
    }

    private void TrackingMidi_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingTrackingUi || _tracking == null || TrackingMidiCombo.SelectedItem is not ComboBoxItem item) return;
        if (int.TryParse(item.Tag as string, out var ch))
        {
            _tracking.Settings.MidiChannel = ch;
            _project?.MarkDirty("tracking");
        }
    }

    private void TrackingFlip_Click(object sender, RoutedEventArgs e)
    {
        var t = _tracking;
        if (t == null) return;
        t.Settings.FingerFlip = !t.Settings.FingerFlip;
        _project?.MarkDirty("tracking");
        RefreshTrackingPanel();
    }

    private void TrackingSkel_Click(object sender, RoutedEventArgs e)
    {
        var t = _tracking;
        if (t == null) return;
        t.Settings.ShowSkeleton = !t.Settings.ShowSkeleton;
        _project?.MarkDirty("tracking");
        RefreshTrackingPanel();
    }

    private void TrackingMirror_Click(object sender, RoutedEventArgs e)
    {
        var t = _tracking;
        if (t == null) return;
        t.Settings.Mirror = !t.Settings.Mirror;
        _project?.MarkDirty("tracking");
        RefreshTrackingPanel();
    }

    private void TrackingInvert_Click(object sender, RoutedEventArgs e)
    {
        var t = _tracking;
        if (t == null) return;
        t.Settings.FingerInvert = !t.Settings.FingerInvert;
        _project?.MarkDirty("tracking");
        RefreshTrackingPanel();
    }

    private void TrackingSmooth_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncingTrackingUi || _tracking == null || TrackingSmoothSlider == null) return;
        _tracking.Settings.Smoothing = TrackingSmoothSlider.Value;
        if (TrackingSmoothText != null)
            TrackingSmoothText.Text = TrackingSmoothSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
        _project?.MarkDirty("tracking");
    }

    private void SyncTrackingUi()
    {
        var s = _tracking?.Settings;
        if (s == null) return;
        _syncingTrackingUi = true;
        try
        {
            if (TrackingSourceCombo != null)
                foreach (var item in TrackingSourceCombo.Items.OfType<ComboBoxItem>())
                    item.IsSelected = string.Equals(item.Tag as string, s.Source, StringComparison.OrdinalIgnoreCase);
            if (TrackingMidiCombo != null)
                foreach (var item in TrackingMidiCombo.Items.OfType<ComboBoxItem>())
                    if (int.TryParse(item.Tag as string, out var ch) && ch == s.MidiChannel)
                        item.IsSelected = true;
            if (TrackingSmoothSlider != null)
            {
                TrackingSmoothSlider.Value = Math.Clamp(s.Smoothing, 0.0, 0.95);
                if (TrackingSmoothText != null)
                    TrackingSmoothText.Text = TrackingSmoothSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
            }
            if (TrackingFlipBtn != null)
            {
                TrackingFlipBtn.Style = (Style)FindResource(s.FingerFlip ? "SegBtnOn" : "SegBtn");
                if (TrackingFlipBtnText != null) TrackingFlipBtnText.Text = s.FingerFlip ? "FLIP ON" : "FLIP";
            }
            if (TrackingSkelBtn != null)
            {
                TrackingSkelBtn.Style = (Style)FindResource(s.ShowSkeleton ? "SegBtnOn" : "SegBtn");
                if (TrackingSkelBtnText != null) TrackingSkelBtnText.Text = s.ShowSkeleton ? "SKEL ON" : "SKEL";
            }
            if (TrackingMirrorBtn != null)
            {
                TrackingMirrorBtn.Style = (Style)FindResource(s.Mirror ? "SegBtnOn" : "SegBtn");
                if (TrackingMirrorBtnText != null) TrackingMirrorBtnText.Text = s.Mirror ? "MIRROR ON" : "MIRROR";
            }
            if (TrackingInvertBtn != null)
            {
                TrackingInvertBtn.Style = (Style)FindResource(s.FingerInvert ? "SegBtnOn" : "SegBtn");
                if (TrackingInvertBtnText != null) TrackingInvertBtnText.Text = s.FingerInvert ? "INVERT ON" : "INVERT";
            }
        }
        finally { _syncingTrackingUi = false; }
        RefreshTrackingPanel();
    }

    private void RefreshTrackingPanel()
    {
        var t = _tracking;
        if (t == null) return;
        var on = t.Settings.Enabled;
        if (TrackingBtn != null)
            TrackingBtn.Style = (Style)FindResource(on ? "SegBtnOn" : "SegBtn");
        if (TrackingBtnText != null) TrackingBtnText.Text = on ? "ON" : "OFF";
        if (TrackingInfoText != null)
            TrackingInfoText.Text = on ? $"{t.Source} · {t.Status}" : "off";
        if (TrackingStatusText != null)
        {
            if (!on)
            {
                TrackingStatusText.Text = "sinais neutros — uniforms u_tracking_* em 0";
            }
            else
            {
                var bus = t.Bus;
                TrackingStatusText.Text =
                    $"p={t.Presence:F2} m={t.Motion:F2} c=({t.CenterX:F2},{t.CenterY:F2}) hL={t.HandLeftUp:F2} hR={t.HandRightUp:F2} b={t.BlobCount}\n" +
                    $"sig e={bus.EnergyE.Value:F2} d={bus.DensityE.Value:F2} s={bus.SpeedE.Value:F2} coh={bus.CoherenceE.Value:F2} amb={bus.AmbientE.Value:F2} z=[{string.Join(' ', bus.ZoneE.Select(z => z.Value.ToString("F2")))}]";
            }
        }
    }



}
