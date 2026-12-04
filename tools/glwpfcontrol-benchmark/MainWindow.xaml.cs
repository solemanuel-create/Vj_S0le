using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using OpenTK.Windowing.Common;
using OpenTK.Wpf;
using Vj_S0le_0.Core;
using Vj_S0le_0.Media;
using Vj_S0le_0.Render;

namespace glwpfcontrol_benchmark;

public partial class MainWindow : Window
{
    private static readonly TimeSpan WarmupDuration = TimeSpan.FromSeconds(3);
    private const int TargetFps = 60;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly FrameTimer _frameTimer = new(1.0);
    private readonly List<double> _samples = new();
    private readonly int _durationSeconds;
    private FileLogger? _logger;
    private ModuleManager? _modules;
    private MediaModule? _media;
    private OpenTkRenderModule? _renderModule;
    private TimeSpan _measurementStart;
    private TimeSpan _bucketStart;
    private TimeSpan _lastRenderTime;
    private double _renderPhase;
    private long _measurementFrames;
    private int _bucketFrames;
    private bool _measurementStarted;
    private bool _finished;
    private bool _shutdown;
    private string _renderer = "unknown";
    private string _version = "unknown";

    public MainWindow()
    {
        InitializeComponent();
        _durationSeconds = GetDurationSeconds();
        GlControl.Start(new GLWpfControlSettings
        {
            MajorVersion = 4,
            MinorVersion = 5,
            Profile = ContextProfile.Compatability
        });
    }

    private void GlControl_OnRender(TimeSpan delta)
    {
        if (_modules == null)
            InitializeModules();

        if (_modules == null) return;
        if (_renderer == "unknown" && _renderModule != null)
        {
            _renderer = _renderModule.GlRenderer;
            _version = _renderModule.GlVersion;
        }

        var now = _clock.Elapsed;
        var renderElapsed = now - _lastRenderTime;
        _lastRenderTime = now;
        _renderPhase += renderElapsed.TotalSeconds * TargetFps;
        if (_renderPhase < 1) return;
        _renderPhase -= 1;

        _frameTimer.Tick();
        _modules.UpdateAll(_frameTimer.DeltaTime);
        _modules.RenderAll();

        if (!_measurementStarted)
        {
            if (now < WarmupDuration) return;
            _measurementStarted = true;
            _measurementStart = now;
            _bucketStart = now;
            return;
        }

        _measurementFrames++;
        _bucketFrames++;
        var bucketElapsed = now - _bucketStart;
        if (bucketElapsed >= TimeSpan.FromSeconds(1))
        {
            var fps = _bucketFrames / bucketElapsed.TotalSeconds;
            _samples.Add(fps);
            StatusText.Text = $"{fps:F2} FPS | {_renderer}";
            _bucketFrames = 0;
            _bucketStart = now;
        }

        if (now - _measurementStart >= TimeSpan.FromSeconds(_durationSeconds))
            Finish(now);
    }

    private void Finish(TimeSpan now)
    {
        if (_finished) return;
        _finished = true;

        var elapsed = now - _measurementStart;
        var average = _measurementFrames / elapsed.TotalSeconds;
        var minimum = _samples.Count == 0 ? 0 : _samples.Min();
        var maximum = _samples.Count == 0 ? 0 : _samples.Max();
        var logPath = Path.Combine(AppContext.BaseDirectory,
            $"benchmark-{DateTime.UtcNow:yyyyMMdd-HHmmss}.log");
        var log = new StringBuilder()
            .AppendLine("Renderer=OpenTK.GLWpfControl with production MediaModule and ModuleManager")
            .AppendLine("Scene=production ImageMediaSource sample rendered by OpenTK RenderModule port with WPF overlay")
            .AppendLine($"GLRenderer={_renderer}")
            .AppendLine($"GLVersion={_version}")
            .AppendLine($"ClientPixels={GetClientSize()}")
            .AppendLine($"GLControlSizeDip={GlControl.ActualWidth.ToString("F0", CultureInfo.InvariantCulture)}x{GlControl.ActualHeight.ToString("F0", CultureInfo.InvariantCulture)}")
            .AppendLine($"SampleSize={_renderModule?.TextureWidth}x{_renderModule?.TextureHeight}")
            .AppendLine($"TargetFps={TargetFps}")
            .AppendLine($"WarmupSeconds={WarmupDuration.TotalSeconds.ToString("F0", CultureInfo.InvariantCulture)}")
            .AppendLine($"MeasuredSeconds={elapsed.TotalSeconds.ToString("F2", CultureInfo.InvariantCulture)}")
            .AppendLine($"Frames={_measurementFrames}")
            .AppendLine($"AverageFps={average.ToString("F2", CultureInfo.InvariantCulture)}")
            .AppendLine($"MinOneSecondBucketFps={minimum.ToString("F2", CultureInfo.InvariantCulture)}")
            .AppendLine($"MaxOneSecondBucketFps={maximum.ToString("F2", CultureInfo.InvariantCulture)}")
            .AppendLine("OneSecondBucketsFps=" + string.Join(",", _samples.Select(x => x.ToString("F2", CultureInfo.InvariantCulture))))
            .ToString();
        File.WriteAllText(logPath, log);
        ShutdownModules();
        StatusText.Text = $"Done: {average:F2} FPS ({minimum:F2}-{maximum:F2}) | {Path.GetFileName(logPath)}";
        Dispatcher.BeginInvoke(new Action(Close), DispatcherPriority.Background);
    }

    private void InitializeModules()
    {
        _logger = new FileLogger(Path.Combine(Path.GetTempPath(), "Vj_S0le_0", "glwpf-integration", "logs"));
        _media = new MediaModule(_logger);
        _renderModule = new OpenTkRenderModule(GlControl, _logger);
        _renderModule.SetMediaModule(_media);
        _modules = new ModuleManager(_logger);
        _modules.Add(_media);
        _modules.Add(_renderModule);
        _modules.InitializeAll();

        var samplePath = Path.Combine(Path.GetTempPath(), "Vj_S0le_0", "glwpf-integration", "sample.png");
        Directory.CreateDirectory(Path.GetDirectoryName(samplePath)!);
        if (!File.Exists(samplePath))
            CreateSamplePng(samplePath, 320, 180);
        _media.SetPrimary(samplePath);
        _frameTimer.Reset();
        _lastRenderTime = _clock.Elapsed;
        StatusText.Text = "Initialized production media/module path";
    }

    private static void CreateSamplePng(string path, int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var offset = (y * width + x) * 4;
            pixels[offset] = (byte)(x * 4);
            pixels[offset + 1] = (byte)(y * 4);
            pixels[offset + 2] = 80;
            pixels[offset + 3] = 255;
        }

        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private void ShutdownModules()
    {
        if (_shutdown) return;
        _shutdown = true;
        _modules?.ShutdownAll();
        _logger?.Dispose();
        _logger = null;
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        ShutdownModules();
    }

    private string GetClientSize()
    {
        if (!GetClientRect(new WindowInteropHelper(this).Handle, out var rect))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());

        return $"{rect.Right - rect.Left}x{rect.Bottom - rect.Top}";
    }

    private static int GetDurationSeconds()
    {
        var args = Environment.GetCommandLineArgs();
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--seconds" && int.TryParse(args[i + 1], out var seconds) && seconds > 0)
                return seconds;
        }

        return 60;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetClientRect(IntPtr hWnd, out NativeRect rect);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}