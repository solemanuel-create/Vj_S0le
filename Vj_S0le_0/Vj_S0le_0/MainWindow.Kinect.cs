using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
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
using System.Windows.Threading;
using SharpGL.WPF;
using Vj_S0le_0.Audio;
using Vj_S0le_0.Cinema;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;
using Vj_S0le_0.Mapping;
using Vj_S0le_0.Media;
using Vj_S0le_0.Midi;
using Vj_S0le_0.Output;
using Vj_S0le_0.Piano;
using Vj_S0le_0.Project;
using Vj_S0le_0.Render;
using Vj_S0le_0.Scenes;
using Vj_S0le_0.Shaders;
using Forms = System.Windows.Forms;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 19 — KINECT: modos de layer, mic, power, painel, camera devices. Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class — I7).
/// </summary>
public partial class MainWindow
{
    private void KinectMode_Click(object sender, RoutedEventArgs e)
    {
        var mode = (sender as FrameworkElement)?.Tag as string;
        if (string.IsNullOrWhiteSpace(mode)) return;
        AddKinectLayer(mode);
    }

    private void AddKinectLayer(string mode)
    {
        if (_project == null || _scenes == null)
        {
            if (KinectHint != null) KinectHint.Text = "projeto ainda carregando";
            return;
        }
        var isPointCloudTest = string.Equals(mode, "pointcloud3d-test", StringComparison.OrdinalIgnoreCase);
        if (!_project.Current.Kinect.Enabled && !isPointCloudTest)
        {
            if (KinectHint != null) KinectHint.Text = "Kinect desligado — ligue o botão ON/OFF do painel";
            return;
        }
        try
        {
            _scenes.EnsureScenes(1);
            var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
            var uri = "kinect:" + mode;
            var label = Vj_S0le_0.Media.KinectMediaSource.LabelForMode(mode);
            var existing = scene.Layers.FindIndex(
                l => string.Equals(l.MediaUri, uri, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0)
            {
                _scenes.Reapply();
                SelectLayerByDataId(scene.Layers[existing].Id);
                _piano?.RetargetCamera(uri);
                _tracking?.RetargetCamera(uri);
                if (KinectHint != null) KinectHint.Text = "ja na cena: " + label;
                RefreshMappingContext();
                RefreshLayers();
                return;
            }

            // Kinect v1 SDK ? single-owner e o USB aguenta 1 stream est?vel por vez.
            // Trocar modo = substituir camada/modo anterior (upcycle realista do 1473).
            var oldKinectUris = scene.Layers
                .Where(l => !string.IsNullOrWhiteSpace(l.MediaUri)
                    && l.MediaUri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(l.MediaUri, uri, StringComparison.OrdinalIgnoreCase))
                .Select(l => l.MediaUri)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            scene.Layers.RemoveAll(l => oldKinectUris.Contains(l.MediaUri));
            if (_media != null)
            {
                foreach (var old in oldKinectUris)
                    _media.Release(old);
            }

            var slot = scene.Layers.Count(l =>
                l.MediaUri != null && l.MediaUri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase));
            var (rx, ry, rw, rh) = CameraSlotRect(slot);
            scene.Layers.Add(new LayerData
            {
                Name = "kinect:" + label,
                MediaUri = uri,
                Opacity = 1.0,
                Visible = true,
                Loop = "loop",
                Speed = 1.0,
                RectX = rx,
                RectY = ry,
                RectW = rw,
                RectH = rh
            });
            _scenes.Reapply();
            SelectLayerByDataId(scene.Layers[^1].Id);
            // Kinect v1 SDK is single-owner: skeleton bridge must release device.
            _kinect?.SuspendForVisual();
            // Piano watches the same kinect mode the operator just picked —
            // player index and rawdepth both feed the motion-diff pads.
            _piano?.RetargetCamera(uri);
            _tracking?.RetargetCamera(uri);
            if (_render != null)
                _render.MediaMode = Vj_S0le_0.Render.MediaFillMode.Fit;
            _project.MarkDirty("kinect-add");
            _logger?.Info($"[Kinect] added mode={mode} uri={uri} scene='{scene.Name}' slot={slot}");
            if (KinectHint != null) KinectHint.Text = "conectando: " + label + " (Kinect 1473 / SDK v1.8)";
            RefreshMappingContext();
            RefreshLayers();
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Kinect] add failed: {ex.Message}");
            if (KinectHint != null) KinectHint.Text = "falhou: " + ex.Message;
        }
    }

    /// <summary>Keep the Kinect panel honest after a mode is selected. A
    /// selected layer is not live until its source has published a frame.</summary>
    private void RefreshKinectSourceStatus()
    {
        if (KinectHint == null || _scenes == null) return;
        var source = _scenes.Layers.Select(layer => layer.Source)
            .OfType<KinectMediaSource>().FirstOrDefault();
        if (source == null) return;
        var label = KinectMediaSource.LabelForMode(KinectMediaSource.ParseMode(source.Uri));
        if (source.IsPointCloud && source.TryGetPointCloudFrame(out _, out var count))
        {
            KinectHint.Text = $"ao vivo: {label} · {count:N0} pontos";
            return;
        }
        KinectHint.Text = source.State switch
        {
            MediaSourceState.Loading => "conectando: " + label,
            MediaSourceState.Faulted or MediaSourceState.Missing =>
                "sem imagem: " + (source.LastError ?? "Kinect indisponivel"),
            MediaSourceState.Ready => "ao vivo: " + label,
            _ => "aguardando: " + label
        };
    }

    /// <summary>Toggles the Kinect microphone array on the active kinect
    /// layer: appends/strips the ":mic" URI suffix, which respawns the bridge
    /// with --mic (KFB1 mode=8 PCM packets -> audio bus -> bands/onsets/shaders).</summary>
    private void KinectMic_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null || _scenes == null || _media == null)
        {
            if (KinectHint != null) KinectHint.Text = "projeto ainda carregando";
            return;
        }
        try
        {
            var scene = _project.Current.Scenes[_scenes.EditingSceneIndex];
            // Prefer the selected layer when it is a kinect source; else the
            // first kinect layer in the scene (single-owner: normally one).
            LayerData? target = null;
            var sel = _scenes.EditingLayers.ElementAtOrDefault(_selectedLayerIndex)?.Data;
            if (sel?.MediaUri?.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase) == true)
                target = sel;
            else
                target = scene.Layers.FirstOrDefault(
                    l => l.MediaUri?.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase) == true);
            if (target == null)
            {
                if (KinectHint != null) KinectHint.Text = "adicione um modo Kinect antes de ligar o MIC";
                return;
            }
            var oldUri = target.MediaUri!;
            var hasMic = oldUri.EndsWith(":mic", StringComparison.OrdinalIgnoreCase)
                || oldUri.EndsWith("+mic", StringComparison.OrdinalIgnoreCase)
                || oldUri.EndsWith("-mic", StringComparison.OrdinalIgnoreCase);
            var newUri = hasMic
                ? oldUri.Substring(0, oldUri.Length - 4)
                : oldUri + ":mic";
            _media.Release(oldUri);
            target.MediaUri = newUri;
            _scenes.Reapply();
            _project.MarkDirty("kinect-mic");
            _logger?.Info($"[Kinect] mic {(hasMic ? "off" : "on")} uri={newUri}");
            if (KinectHint != null)
                KinectHint.Text = hasMic
                    ? "MIC desligado — so video"
                    : "MIC ligado — array 4 vias + AEC, PCM 16kHz no barramento de audio";
            UpdateKinectMicButton();
            RefreshLayers();
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Kinect] mic toggle failed: {ex.Message}");
            if (KinectHint != null) KinectHint.Text = "mic falhou: " + ex.Message;
        }
    }

    /// <summary>
    /// REC button: launches tools/kinect-recover.ps1 elevated (UAC). The
    /// script restarts VID_045E devices and re-enumerates USB — the fix for
    /// "Kinect plugged but not recognized / local drivers stuck". Driver
    /// restarts need admin (pnputil CM_* return access-denied unelevated),
    /// so the app can only offer the elevated helper, never do it silently.
    /// </summary>
    /// <summary>
    /// Master power for the whole Kinect path: OFF stops the skeleton bridge
    /// (no retries/USB use) and blocks kinect:* sources — the app hands the
    /// sensor back to Windows so the webcam/local drivers get the budget.
    /// </summary>
    private void KinectPower_Click(object sender, RoutedEventArgs e)
    {
        if (_project == null) return;
        var en = !_project.Current.Kinect.Enabled;
        _project.Current.Kinect.Enabled = en;
        _kinect?.SetEnabled(en);
        if (!en) _media?.ReleaseKinectSources();
        _project.MarkDirty("kinect");
        RefreshKinectPanel();
        StatusText.Text = $"Status: kinect {(en ? "on" : "off")}";
        if (KinectHint != null)
            KinectHint.Text = en
                ? "Kinect ligado — skeleton + fontes kinect:* disponiveis"
                : "Kinect desligado — sensor devolvido ao Windows (USB livre)";
    }

    private void RefreshKinectPanel()
    {
        if (KinectPowerBtn == null) return;
        var en = _project?.Current?.Kinect?.Enabled ?? true;
        KinectPowerBtn.Content = en ? "ON" : "OFF";
        KinectPowerBtn.Opacity = en ? 1.0 : 0.55;
    }

    private void KinectRecover_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var script = FindRepoFile("kinect-recover.ps1");
            if (script == null)
            {
                if (KinectHint != null) KinectHint.Text = "kinect-recover.ps1 nao encontrado (tools/)";
                return;
            }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"",
                Verb = "RunAs",
                UseShellExecute = true
            });
            if (KinectHint != null)
                KinectHint.Text = "REC: recuperacao de drivers solicitada — aceite o UAC na janela do PowerShell";
            _logger?.Info($"[Kinect] recover launched: {script}");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Kinect] recover failed: {ex.Message}");
            if (KinectHint != null) KinectHint.Text = "REC falhou: " + ex.Message;
        }
    }

    /// <summary>Walks up from the exe dir looking for tools/&lt;name&gt; (dev layout).</summary>
    private static string? FindRepoFile(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "tools", name);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private void UpdateKinectMicButton()
    {
        if (KinectMicBtn == null || _project == null || _scenes == null) return;
        if (KinectSectionExp is { IsExpanded: false } && _project.Current.Kinect.Enabled)
            KinectSectionExp.IsExpanded = true;
        var scene = _project.Current.Scenes[_scenes.ActiveSceneIndex];
        var on = scene.Layers.Any(l =>
            l.MediaUri != null
            && l.MediaUri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)
            && (l.MediaUri.EndsWith(":mic", StringComparison.OrdinalIgnoreCase)
                || l.MediaUri.EndsWith("+mic", StringComparison.OrdinalIgnoreCase)
                || l.MediaUri.EndsWith("-mic", StringComparison.OrdinalIgnoreCase)));
        KinectMicBtn.Content = on ? "MIC ON" : "MIC";
    }

    private async System.Threading.Tasks.Task LogCameraDevicesAsync()
    {
        try
        {
            var devices = await Media.WebcamMediaSource.ListDevicesAsync();
            _logger?.Info($"[Media] Cameras ({devices.Length}): {(devices.Length == 0 ? "none" : string.Join(", ", devices))}");
        }
        catch (Exception ex)
        {
            _logger?.Warn($"[Media] Camera list failed: {ex.Message}");
        }
    }

}
