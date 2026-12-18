using System.Windows;

namespace Vj_S0le_0;

public partial class MainWindow
{
    private ShaderBrowserWindow? _shaderBrowser;

    private void StartShaderThumbnailSmoke()
    {
        if (_render == null || _shader == null || !Environment.GetCommandLineArgs().Contains("--smoke-shader-thumbnails")) return;
        var entries = _shader.Entries.Where(e => e.ParseError == null).Take(2).ToArray();
        var renderer = _render;
        var original = _shader.ActiveFile;
        var count = 0;
        var lit = 0;
        void Frame(Shaders.ShaderModule.ShaderEntry entry, byte[]? pixels, int width, int height, string? error)
        {
            if (pixels != null)
                for (var i = 0; i + 3 < pixels.Length; i += 4)
                    if (pixels[i] > 12 || pixels[i + 1] > 12 || pixels[i + 2] > 12) lit++;
            count++;
            if (count < entries.Length) { renderer.PreviewShaderEntry = entries[count]; return; }
            renderer.ShaderThumbnailReady -= Frame;
            renderer.PreviewShaderEntry = null;
            _logger?.Info($"[SMOKE] shader-thumbnails {(lit > 0 && original == _shader.ActiveFile ? "ok" : "fail")} frames={count} lit={lit}");
        }
        if (entries.Length == 0) return;
        renderer.ShaderThumbnailReady += Frame;
        renderer.PreviewShaderEntry = entries[0];
    }

    private void OpenShaderBrowser(string target, string? initial, Action<string> apply)
    {
        if (_render == null || _shader == null) return;
        _shaderBrowser?.Close();
        var renderer = _render;
        var browser = new ShaderBrowserWindow(_shader.Entries, initial, target) { Owner = this };
        _shaderBrowser = browser;
        void Frame(Shaders.ShaderModule.ShaderEntry entry, byte[]? pixels, int width, int height, string? error)
            => browser.Receive(entry, pixels, width, height, error);
        browser.PreviewRequested += entry => renderer.PreviewShaderEntry = entry;
        browser.Applied += apply;
        renderer.ShaderThumbnailReady += Frame;
        browser.Closed += (_, _) =>
        {
            renderer.PreviewShaderEntry = null;
            renderer.ShaderThumbnailReady -= Frame;
            if (ReferenceEquals(_shaderBrowser, browser)) _shaderBrowser = null;
        };
        browser.Show();
    }

    private void ShaderLibrary_Click(object sender, RoutedEventArgs e)
    {
        OpenShaderBrowser("Composição global", _shader?.ActiveFile, file =>
        {
            if (_shader?.SelectByFile(file) == true)
                StatusText.Text = "Status: shader global aplicado · " + file;
        });
    }
}
