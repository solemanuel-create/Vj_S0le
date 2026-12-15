using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Vj_S0le_0.Media;
using Vj_S0le_0.Project;

namespace Vj_S0le_0;

/// <summary>
/// I7 fatia 6 — gravacao H.264 MP4 (Ctrl+R / REC / --record): ToggleRecording,
/// StartRecording, TickCliRecord, UpdateRecordUi, smoke de gravacao e
/// DecodeCheck. Extraido de MainWindow.xaml.cs sem mudanca de logica
/// (partial class). _recorder ficou no principal — lido pelo draw loop,
/// menu e cleanup.
/// </summary>
public partial class MainWindow
{
    // ================= Recording (saida em H.264 MP4) =================

    private void RecordBtn_Click(object sender, RoutedEventArgs e) => ToggleRecording();

    private void ToggleRecording()
    {
        if (_recorder is { IsRecording: true } active)
        {
            var seconds = active.Seconds;
            active.Stop();
            UpdateRecordUi();
            _logger?.Info($"[Recorder] ui stop seconds={seconds:F2} bytes={active.Bytes} path={active.Path}");
            StatusText.Text = $"Status: gravacao salva ({seconds:F1}s, {active.Bytes / 1024 / 1024} MB) | {Path.GetFileName(active.Path)}";
            return;
        }

        var name = SafeFileName(_project?.Current.Name ?? "vj");
        var path = Path.Combine(DataDir, "recordings", $"{name}_{DateTimeOffset.Now:yyyyMMdd-HHmmss}.mp4");
        if (StartRecording(path, "ui"))
            StatusText.Text = $"Status: gravando {Path.GetFileName(path)} (Ctrl+R ou REC para parar)";
        else
            StatusText.Text = $"Status: falha ao gravar: {_recorder?.LastError ?? "sem viewport"}";
    }

    /// <summary>Start recording the composited GL viewport (Ctrl+R / REC / --record).</summary>
    private bool StartRecording(string path, string reason)
    {
        if (_render == null)
        {
            _logger?.Warn("[Recorder] no render module");
            return false;
        }
        if (_recorder is { IsRecording: true }) return false;

        var w = _render.ViewportWidth;
        var h = _render.ViewportHeight;
        if (w < 16 || h < 16)
        {
            _logger?.Warn($"[Recorder] viewport too small: {w}x{h}");
            return false;
        }

        _recorder ??= new VideoRecorder(_logger!);
        _render.Recorder = _recorder;
        if (!_recorder.Start(path, w, h, 60))
        {
            _logger?.Error($"[Recorder] start failed ({reason}): {_recorder.LastError}");
            return false;
        }

        _logger?.Info($"[Recorder] start ({reason}) {path}");
        UpdateRecordUi();
        return true;
    }

    /// <summary>
    /// --record <arquivo>: start as soon as the GL viewport has a real size.
    /// The CLI path cannot start in TryInitialize because the control is still
    /// 0x0 there; waiting for the first frames also avoids a black opening.
    /// </summary>
    private void TickCliRecord()
    {
        if (_recordArg == null || _cliRecordStarted || _smokeRecord) return;
        if (_render == null || _render.ViewportWidth < 16 || _render.ViewportHeight < 16) return;
        _cliRecordStarted = true;
        if (!StartRecording(_recordArg, "cli"))
            _logger?.Error($"[Recorder] CLI record failed: {_recorder?.LastError ?? "unknown"}");
        else
            _logger?.Info($"[Recorder] CLI recording -> {_recordArg}");
    }

    private void UpdateRecordUi()
    {
        if (RecordBtn == null) return;
        var recording = _recorder is { IsRecording: true };
        RecordBtn.Content = recording ? "PARAR" : "REC";
        RecordBtn.Foreground = recording
            ? Brushes.OrangeRed
            : (Brush)(TryFindResource("Acc") ?? Brushes.White);
        RecordBtn.ToolTip = recording
            ? "Parar e salvar o MP4"
            : "Gravar a saida em MP4 H.264 (Ctrl+R)";
    }

    /// <summary>
    /// Non-blocking smoke: starts a 4 s recording on the render loop, then
    /// finalizes, decodes the file with the app's own Media Foundation reader
    /// and compares the top-left/bottom-left pixels with the live framebuffer.
    /// That proves the MP4 is readable and upright, not just that a file exists.
    /// </summary>
    private void TickRecordSmoke(int elapsed)
    {
        if (_render == null || !_initialized) return;
        if (_smokeRecordStartElapsed < 0)
        {
            if (elapsed < 3) return;
            var path = Path.Combine(DataDir, "recordings", $"smoke_{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.mp4");
            if (!StartRecording(path, "smoke"))
            {
                _smokeRecordDone = true;
                _smokeRecordStatus = "start-fail:" + (_recorder?.LastError ?? "unknown");
                return;
            }
            _smokeRecordStartElapsed = elapsed;
            _logger?.Info($"[SMOKE] record start {path} {_render.ViewportWidth}x{_render.ViewportHeight}");
            return;
        }

        if (elapsed - _smokeRecordStartElapsed < 4) return;
        FinishSmokeRecording();
    }

    private void FinishSmokeRecording()
    {
        _smokeRecordDone = true;
        var recorder = _recorder;
        if (recorder == null)
        {
            _smokeRecordStatus = "no-recorder";
            return;
        }

        var expectedTop = recorder.LastTopCenter;
        var expectedBottom = recorder.LastBottomCenter;
        var expectedW = recorder.Width;
        var expectedH = recorder.Height;
        var path = recorder.Path;
        var submitted = recorder.FramesSubmitted;
        recorder.Stop();
        var bytes = recorder.Bytes;
        var frames = recorder.FramesWritten;
        var dropped = recorder.FramesDropped;
        var skipped = recorder.FramesSkipped;
        var encodeError = recorder.LastError;

        if (encodeError != null)
        {
            _smokeRecordStatus = "encode-fail:" + encodeError;
            _logger?.Error($"[SMOKE] record encode failed: {encodeError}");
            return;
        }
        if (!File.Exists(path) || bytes < 50_000)
        {
            _smokeRecordStatus = $"no-file:bytes={bytes}";
            _logger?.Error($"[SMOKE] record file missing or too small: {path} bytes={bytes}");
            return;
        }

        try
        {
            var handles0 = System.Diagnostics.Process.GetCurrentProcess().HandleCount;
            var first = DecodeCheck(path, expectedTop, expectedBottom, expectedW, expectedH);
            if (first.Fail != null)
            {
                _smokeRecordStatus = first.Fail;
                _logger?.Error($"[SMOKE] record {first.Fail}");
                return;
            }
            var handles1 = System.Diagnostics.Process.GetCurrentProcess().HandleCount;

            // Second pass: opening and closing a clip twice must not grow the
            // process by a fixed amount each time, i.e. no leak per playback.
            var second = DecodeCheck(path, expectedTop, expectedBottom, expectedW, expectedH);
            var handles2 = System.Diagnostics.Process.GetCurrentProcess().HandleCount;
            _logger?.Info($"[SMOKE] record decode cycles: first={(first.Ok ? "ok" : "fail")} second={(second.Ok ? "ok" : "fail")}"
                          + $" handles={handles0}->{handles1}->{handles2} (per cycle: {handles1 - handles0}, {handles2 - handles1})");

            var orientOk = first.Ok && second.Ok;
            _smokeRecordStatus = $"{(orientOk ? "ok" : "orient-fail")}:bytes={bytes}:frames={frames}/{submitted}:dropped={dropped}:skipped={skipped}"
                                 + $":size={first.Width}x{first.Height}:orient={(orientOk ? "ok" : $"top={first.TopDiff},bottom={first.BottomDiff}")}:signal={first.Signal}";
            _logger?.Info($"[SMOKE] record {_smokeRecordStatus} path={path}"
                          + $" top_gl=({expectedTop.B},{expectedTop.G},{expectedTop.R}) top_mp4=({first.Top.B},{first.Top.G},{first.Top.R})"
                          + $" bottom_gl=({expectedBottom.B},{expectedBottom.G},{expectedBottom.R}) bottom_mp4=({first.Bottom.B},{first.Bottom.G},{first.Bottom.R})");
            if (!orientOk) _logger?.Error("[SMOKE] recorded video is not upright or colors are off");
        }
        catch (Exception ex)
        {
            _smokeRecordStatus = "decode-error:" + ex.GetType().Name;
            _logger?.Error("[SMOKE] record verify failed", ex);
        }
    }

    /// <summary>
    /// Open the recorded MP4 with the app's own reader and compare the top and
    /// bottom center pixels with the live framebuffer sample. Returns the diffs
    /// so a flip (top/bottom swapped) shows up as a mismatch, not a guess.
    /// </summary>
    private (bool Ok, string? Fail, int Width, int Height, int Signal, int TopDiff, int BottomDiff,
        Vj_S0le_0.Media.VideoRecorder.PixelSample Top, Vj_S0le_0.Media.VideoRecorder.PixelSample Bottom)
        DecodeCheck(string path, Vj_S0le_0.Media.VideoRecorder.PixelSample expectedTop,
            Vj_S0le_0.Media.VideoRecorder.PixelSample expectedBottom, int expectedW, int expectedH)
    {
        try
        {
            using var source = new MediaFoundationVideoSource("smoke-record", path, _logger!, preferNv12: false);
            source.Open();
            var px = source.PixelsBgra;
            if (source.State != MediaSourceState.Ready || px == null)
                return (false, "decode-fail:" + (source.LastError ?? source.State.ToString()), 0, 0, 0, 0, 0, default, default);

            var w = source.Width;
            var h = source.Height;
            if (w != expectedW || h != expectedH)
                return (false, $"size-fail:{w}x{h}!={expectedW}x{expectedH}", w, h, 0, 0, 0, default, default);

            var topIndex = (w / 2) * 4;
            var bottomIndex = ((h - 1) * w + w / 2) * 4;
            if (px.Length < bottomIndex + 4)
                return (false, $"buffer-fail:{px.Length}", w, h, 0, 0, 0, default, default);

            static int Diff(int a, int b) => Math.Abs(a - b);
            var topDiff = Math.Max(Diff(expectedTop.B, px[topIndex]), Math.Max(Diff(expectedTop.G, px[topIndex + 1]), Diff(expectedTop.R, px[topIndex + 2])));
            var bottomDiff = Math.Max(Diff(expectedBottom.B, px[bottomIndex]),
                Math.Max(Diff(expectedBottom.G, px[bottomIndex + 1]), Diff(expectedBottom.R, px[bottomIndex + 2])));
            var orientOk = topDiff <= 56 && bottomDiff <= 56;
            var signal = Math.Max(Diff(expectedTop.G, expectedBottom.G), Diff(expectedTop.B, expectedBottom.B));
            var top = new Vj_S0le_0.Media.VideoRecorder.PixelSample(px[topIndex], px[topIndex + 1], px[topIndex + 2]);
            var bottom = new Vj_S0le_0.Media.VideoRecorder.PixelSample(px[bottomIndex], px[bottomIndex + 1], px[bottomIndex + 2]);
            return (orientOk, null, w, h, signal, topDiff, bottomDiff, top, bottom);
        }
        catch (Exception ex)
        {
            _logger?.Error("[SMOKE] record verify failed", ex);
            return (false, "decode-error:" + ex.GetType().Name, 0, 0, 0, 0, 0, default, default);
        }
    }

}
