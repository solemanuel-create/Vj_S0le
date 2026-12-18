using System;
using System.Linq;
using System.Windows.Controls;

namespace Vj_S0le_0;

public partial class MainWindow
{
    private EffectBrowserWindow? _effectBrowser;

    private void StartEffectPreviewSmoke()
    {
        if (_render == null || !System.Environment.GetCommandLineArgs().Contains("--smoke-effect-preview")) return;
        var renderer = _render;
        var originalMode = _generative?.Mode;
        var frames = 0;
        var lit = 0;
        void Frame(byte[] pixels, int width, int height)
        {
            frames++;
            for (var i = 0; i + 3 < pixels.Length; i += 4)
                if (pixels[i] > 12 || pixels[i + 1] > 12 || pixels[i + 2] > 12) lit++;
            if (frames == 3) renderer.PreviewEffectMode = "acid";
            if (frames < 6) return;
            renderer.PreviewEffectMode = null;
            renderer.EffectPreviewReady -= Frame;
            _logger?.Info($"[SMOKE] effect-preview {(lit > 0 && originalMode == _generative?.Mode ? "ok" : "fail")} frames={frames} lit={lit}");
        }
        renderer.EffectPreviewReady += Frame;
        renderer.PreviewEffectMode = "geometry";
    }


    private void OpenEffectBrowser(System.Action<string> apply, string? initial)
    {
        if (_render == null) return;
        _effectBrowser?.Close();
        var renderer = _render;
        var browser = new EffectBrowserWindow(initial) { Owner = this };
        _effectBrowser = browser;
        void Frame(byte[] pixels, int width, int height) => browser.ShowFrame(pixels, width, height);
        browser.PreviewChanged += mode => renderer.PreviewEffectMode = mode;
        browser.Applied += apply;
        renderer.EffectPreviewReady += Frame;
        browser.Closed += (_, _) =>
        {
            renderer.PreviewEffectMode = null;
            renderer.EffectPreviewReady -= Frame;
            if (ReferenceEquals(_effectBrowser, browser)) _effectBrowser = null;
        };
        renderer.PreviewEffectMode = browser.SelectedMode;
        browser.Show();
    }
}
