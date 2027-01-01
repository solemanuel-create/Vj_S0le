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
/// I7 fatia 20 — SMOKES: toda a infra de testes --smoke-* (output, scene, midi, piano, audio, shader, generative, cinema, videoart, wall, mapping, webcam, kinect, tracking, media, autosave, resource usage, summary). Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class — I7).
/// </summary>
/// <summary>
/// SMOKES — Kinect/tracking, mídia local e vídeo.
/// </summary>
public partial class MainWindow
{
    /// <summary>
    /// Reports what the Kinect actually delivers: connection, skeleton frames
    /// received and joints tracked. "Connected" alone proves nothing — a sensor
    /// with no one in front of it still connects, and that is exactly the state
    /// that fools an operator.
    /// </summary>
    private void RunKinectSmoke()
    {
        _smokeKinectDone = true;
        var k = _kinect;
        if (k == null)
        {
            _smokeKinectStatus = "no-module";
            return;
        }
        try
        {
            var since = k.SecondsSinceSkeleton;
            _smokeKinectStatus = k.IsConnected
                ? $"ok:bridge=live:frames={k.SkeletonFrames}:joints={k.TrackedJoints}" +
                  $":since_s={(since < 0 ? "none" : since.ToString("F1"))}" +
                  (k.SkeletonFrames == 0 ? ":NO-BODY(ninguem em frente ao sensor)" : "")
                : $"unavailable:{(k.LastError ?? "unknown")}";
            _logger?.Info($"[SMOKE] kinect {_smokeKinectStatus}");
        }
        catch (Exception ex)
        {
            _smokeKinectStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] kinect failed", ex);
        }
    }

    private void RunTrackingSmoke()
    {
        _smokeTrackingDone = true;
        var t = _tracking;
        if (t == null)
        {
            _smokeTrackingStatus = "no-module";
            return;
        }
        try
        {
            var wasEnabled = t.Enabled;
            var oldSource = t.Settings.Source;
            var oldSmoothing = t.Settings.Smoothing;
            t.InjectSyntheticForSmoke();
            // allow smoothing to settle deterministically
            for (int i = 0; i < 4; i++) t.Update(1.0 / 30.0);
            var ok = t.Enabled
                && t.Presence > 0.5f
                && t.HandRightUp > 0.5f
                && t.HandLeftUp < 0.5f
                && t.CenterX > 0.3f && t.CenterX < 0.7f
                && t.Status == "synthetic";
            _smokeTrackingStatus = (ok ? "ok" : "fail")
                + $":presence={t.Presence:F2}:motion={t.Motion:F2}:cx={t.CenterX:F2}:cy={t.CenterY:F2}"
                + $":handL={t.HandLeftUp:F2}:handR={t.HandRightUp:F2}:status={t.Status}";

            // webcam_motion: frame-diff path without a camera — inject two
            // synthetic BGRA frames (static, then a bright block on the right)
            // and verify motion/presence/centroid respond.
            var wc = SmokeWebcamMotion(t);
            _smokeTrackingStatus += $":webcam={(wc ? "ok" : "fail")}";
            // kinect_depth: absolute proximity signals — inject frames and
            // verify presence holds even with a STATIC subject (the whole
            // point vs. the diff-based webcam path), no hardware needed.
            var kd = SmokeKinectDepth(t);
            _smokeTrackingStatus += $":kinectdepth={(kd ? "ok" : "fail")}";
            // restore neutral/off (no side effects)
            t.Settings.Enabled = wasEnabled;
            t.Settings.Source = oldSource;
            t.Settings.Smoothing = oldSmoothing;
            if (!wasEnabled)
            {
                t.Settings.Enabled = false;
                t.Update(0);
            }
            _logger?.Info($"[SMOKE] tracking {_smokeTrackingStatus}");
        }
        catch (Exception ex)
        {
            _smokeTrackingStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] tracking failed", ex);
        }
    }

    /// <summary>
    /// Smoke do caminho kinect_depth sem hardware: injeta frames BGRA
    /// (rawdepth-like: campo escuro + bloco claro à direita) e confere os
    /// sinais absolutos — presença se mantém com o sujeito PARADO (sem diff),
    /// centroide puxa para o bloco e status = kinect_depth:tracking.
    /// </summary>
    private bool SmokeKinectDepth(Vj_S0le_0.Tracking.TrackingModule t)
    {
        const int w = 160, h = 120;
        var frameA = new byte[w * h * 4];
        var frameB = new byte[w * h * 4];
        for (int i = 0; i < w * h; i++)
        {
            frameA[i * 4 + 0] = 20; frameA[i * 4 + 1] = 20; frameA[i * 4 + 2] = 20; frameA[i * 4 + 3] = 255;
            frameB[i * 4 + 0] = 20; frameB[i * 4 + 1] = 20; frameB[i * 4 + 2] = 20; frameB[i * 4 + 3] = 255;
        }
        for (int y = 0; y < h / 2; y++)
            for (int x = w / 2; x < w; x++)
            {
                int i = (y * w + x) * 4;
                frameB[i + 0] = 240; frameB[i + 1] = 240; frameB[i + 2] = 240;
            }

        var oldSource = t.Settings.Source;
        var oldSmoothing = t.Settings.Smoothing;
        try
        {
            t.Settings.Source = "kinect_depth";
            t.Settings.Smoothing = 0.0;
            t.RetargetCamera(null);

            t.InjectFrameForSmoke(frameA, w, h);
            for (int i = 0; i < 3; i++) { t.InjectFrameForSmoke(frameA, w, h); t.Update(0.1); }
            // sujeito PARADO por vários frames: presença absoluta deve
            // persistir (no webcam_motion o diff tenderia a zero conforme o
            // fundo aprende). Re-injeta a cada tick — o core só processa
            // quando há frame novo.
            for (int i = 0; i < 10; i++) { t.InjectFrameForSmoke(frameB, w, h); t.Update(0.1); }

            var ok = t.Presence > 0.05f
                && t.CenterX > 0.55f
                && t.HandRightUp > 0.01f
                && t.Status == "kinect_depth:tracking";
            _logger?.Info($"[SMOKE] tracking kinect_depth p={t.Presence:F2} m={t.Motion:F2} cx={t.CenterX:F2} hR={t.HandRightUp:F2} status={t.Status}");
            return ok;
        }
        catch (Exception ex)
        {
            _logger?.Error("[SMOKE] tracking kinect_depth failed", ex);
            return false;
        }
        finally
        {
            t.Settings.Source = oldSource;
            t.Settings.Smoothing = oldSmoothing;
        }
    }

    private void RunMediaSmoke()
    {
        _smokeMediaDone = true;
        if (_media == null)
        {
            _smokeMediaStatus = "no-media-module";
            _logger?.Error("[SMOKE] media: module missing");
            return;
        }
        try
        {
            var baseDir = Path.Combine(AppContext.BaseDirectory, "media");
            Directory.CreateDirectory(baseDir);

            var missing = _media.Resolve(Path.Combine(baseDir, "missing.png"));
            _smokeMediaMissingOk = missing.State == Vj_S0le_0.Media.MediaSourceState.Missing;

            var pngPath = Path.Combine(baseDir, "smoke-test.png");
            CreateSmokePng(pngPath, 64, 64);
            var png = _media.Resolve(pngPath);
            _smokeMediaPngOk = png.State == Vj_S0le_0.Media.MediaSourceState.Ready && png.PixelsBgra != null;

            var jpgPath = Path.Combine(baseDir, "smoke-test.jpg");
            CreateSmokeJpeg(jpgPath, 64, 64);
            var jpg = _media.Resolve(jpgPath);
            _smokeMediaJpgOk = jpg.State == Vj_S0le_0.Media.MediaSourceState.Ready && jpg.PixelsBgra != null;

            // 4K gate: generated here so it never depends on a sample being
            // present on the machine. Catches texture-size limits and the
            // 3840*2160*4 = 31 MB copy path, which 64x64 assets cannot.
            var uhdPath = Path.Combine(baseDir, "smoke-uhd.png");
            try
            {
                CreateSmokePng(uhdPath, 3840, 2160);
                var uhd = _media.Resolve(uhdPath);
                _smokeMediaUhdOk = uhd.State == Vj_S0le_0.Media.MediaSourceState.Ready &&
                                   uhd.PixelsBgra != null && uhd.Width == 3840 && uhd.Height == 2160;
                if (!_smokeMediaUhdOk)
                    _logger?.Warn($"[SMOKE] uhd: state={uhd.State} {uhd.Width}x{uhd.Height} err={uhd.LastError}");
            }
            catch (Exception ex)
            {
                _smokeMediaUhdOk = false;
                _logger?.Warn($"[SMOKE] uhd probe failed: {ex.Message}");
            }

            // Video and WebM need the render loop to pump frames, so check them
            // from the smoke timer instead of blocking the UI thread here.
            var mp4 = _mediaFile ?? FindSmokeVideo();
            _smokeMediaMp4 = mp4 == null ? "no-sample" : "pending";
            _smokeMediaVideo = mp4 == null ? null : _media.Resolve(mp4);

            var webmPath = Path.Combine(baseDir, "sample.webm");
            _smokeMediaWebm = "n/a";
            _smokeMediaWebmSource = null;
            if (File.Exists(webmPath))
            {
                _smokeMediaWebm = "pending";
                _smokeMediaWebmSource = _media.Resolve(webmPath);
            }

            _smokeMediaDeadline = DateTimeOffset.UtcNow.AddSeconds(12);
            PollMediaSmoke();
        }
        catch (Exception ex)
        {
            _smokeMediaStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] media smoke failed", ex);
        }
    }

    private void PollMediaSmoke()
    {
        if (_smokeMediaVideo == null && _smokeMediaWebmSource == null) return;
        try
        {
            if (_smokeMediaVideo != null && _smokeMediaMp4 == "pending")
            {
                _smokeMediaMp4 = EvaluateVideoSource(_smokeMediaVideo);
                if (_smokeMediaMp4 != "pending") _smokeMediaVideo = null;
            }
            if (_smokeMediaWebmSource != null && _smokeMediaWebm == "pending")
            {
                _smokeMediaWebm = EvaluateVideoSource(_smokeMediaWebmSource);
                if (_smokeMediaWebm != "pending") _smokeMediaWebmSource = null;
            }

            if (_smokeMediaMp4 == "pending" || _smokeMediaWebm == "pending")
            {
                if (DateTimeOffset.UtcNow < _smokeMediaDeadline) return;
                if (_smokeMediaMp4 == "pending") _smokeMediaMp4 = "timeout";
                if (_smokeMediaWebm == "pending") _smokeMediaWebm = "timeout";
            }

            var ok = _smokeMediaMissingOk && _smokeMediaPngOk && _smokeMediaJpgOk && _smokeMediaUhdOk &&
                     (_smokeMediaMp4 == "ok" || _smokeMediaMp4 == "no-sample");
            var detail = $"png={_smokeMediaPngOk} jpg={_smokeMediaJpgOk} uhd={_smokeMediaUhdOk} " +
                         $"mp4={_smokeMediaMp4} webm={_smokeMediaWebm} missing={_smokeMediaMissingOk}";
            _smokeMediaStatus = ok ? $"ok {detail}" : $"fail {detail}";
            _logger?.Info($"[SMOKE] media {_smokeMediaStatus}");
        }
        catch (Exception ex)
        {
            _smokeMediaStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] media smoke failed", ex);
            _smokeMediaVideo = null;
            _smokeMediaWebmSource = null;
        }
    }

    private static string EvaluateVideoSource(Vj_S0le_0.Media.IMediaSource src)
    {
        if (src.State == Vj_S0le_0.Media.MediaSourceState.Ready && src.HasFrame) return "ok";
        if (src.State == Vj_S0le_0.Media.MediaSourceState.Faulted || src.State == Vj_S0le_0.Media.MediaSourceState.Missing)
            return src.State.ToString();
        return "pending";
    }

    private void RunVideoSmoke()
    {
        _smokeVideoDone = true;
        if (_media == null) { _smokeVideoStatus = "no-media-module"; return; }
        try
        {
            var video = _mediaFile ?? FindSmokeVideo();
            if (video == null)
            {
                _smokeVideoStatus = "no-sample";
                _logger?.Warn("[SMOKE] video: no local mp4/webm sample found");
                return;
            }
            // Never block the UI thread: the render loop feeds Media Foundation.
            _smokeVideoSource = _media.Resolve(video);
            _smokeVideoDeadline = DateTimeOffset.UtcNow.AddSeconds(12);
            PollVideoSmoke();
        }
        catch (Exception ex)
        {
            _smokeVideoStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] video smoke failed", ex);
        }
    }

    private void PollVideoSmoke()
    {
        var src = _smokeVideoSource;
        if (src == null) return;
        try
        {
            if (src.State == Vj_S0le_0.Media.MediaSourceState.Ready && src.HasFrame)
            {
                var backend = src.GetType().Name;
                _smokeVideoStatus = $"ok:{src.Width}x{src.Height}:{backend}";
                _logger?.Info($"[SMOKE] video ok {src.Width}x{src.Height} backend={backend} uri={src.Uri}");
                _smokeVideoSource = null;
                return;
            }
            if (src.State == Vj_S0le_0.Media.MediaSourceState.Faulted || src.State == Vj_S0le_0.Media.MediaSourceState.Missing)
            {
                _smokeVideoStatus = $"unavailable:{src.State}:{src.LastError}";
                _logger?.Warn($"[SMOKE] video unavailable {src.State} {src.LastError}");
                _smokeVideoSource = null;
                return;
            }
            if (DateTimeOffset.UtcNow >= _smokeVideoDeadline)
            {
                _smokeVideoStatus = $"timeout:{src.State}:{src.LastError}";
                _logger?.Warn($"[SMOKE] video timeout state={src.State} err={src.LastError}");
                _smokeVideoSource = null;
            }
        }
        catch (Exception ex)
        {
            _smokeVideoStatus = "error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] video smoke failed", ex);
            _smokeVideoSource = null;
        }
    }

}
