using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Media;

public sealed class MediaModule : IModule
{
    private readonly ILogger _logger;
    private readonly Dictionary<string, IMediaSource> _sources = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTime> _sourceLastAccess = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();
    private static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".bmp" };
    // Keep in sync with the VIDEO LOCAL picker in MainWindow (VideoPick_Click):
    // a file the UI offers must reach a real decoder, not a placeholder.
    // Media Foundation decodes these natively on Win10+ (MKV/ASF/MPEG-4/AVI);
    // whatever MF rejects still gets the WPF MediaPlayer fallback in Resolve.
    private static readonly HashSet<string> VideoExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".webm", ".mov", ".avi", ".mkv", ".m4v", ".wmv", ".ts", ".mpg", ".mpeg"
    };
    /// <summary>Limite máximo de sources em cache (LRU). Evita crescimento
    /// indefinido em sessões longas de VJ com muitos clips. Referência:
    /// MediaCache LRU, MoonLight memory strategy.</summary>
    private const int MaxCachedSources = 32;

    public string Name => "Media";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }
    public IReadOnlyDictionary<string, IMediaSource> Sources => _sources;
    public IMediaSource? PrimarySource { get; private set; }

    /// <summary>
    /// Sink for NDI audio PCM (mono float, source sample rate). Wired by the
    /// shell to the audio analyzer; null = NDI audio is dropped as before.
    /// </summary>
    public Action<float[], int>? PcmSink { get; set; }

    public MediaModule(ILogger logger)
    {
        _logger = logger;
    }

    public void Initialize()
    {
        try
        {
            Health = ModuleHealth.Healthy;
            _logger.Info("[Media] Ready. Images: png/jpg/jpeg/bmp. Video: MF SourceReader (WPF fallback). Webcam: MediaCapture FrameReader.");
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Media] Initialize failed", ex);
        }
    }

    public void Update(double deltaTime)
    {
        if (Health == ModuleHealth.Faulted) return;
        // Snapshot fora do trabalho: s.Update() pode bloquear (webcam faz
        // StopAsync().Wait(2000) no compact) e _gate e' tomado por Resolve/
        // SetPreferredCameraBus em outras threads — segurar o lock durante
        // o update inteiro media Monitor.Enter_Slowpath no render thread
        // (stack 2026-12-28: UI thread travada dentro de MediaModule.Update).
        IMediaSource[] snapshot;
        lock (_gate) snapshot = _sources.Values.ToArray();
        var degraded = false;
        string? degradedErr = null;
        foreach (var s in snapshot)
        {
            try { s.Update(deltaTime); }
            catch (Exception ex)
            {
                degraded = true;
                degradedErr = ex.Message;
                _logger.Error($"[Media] Update failed: {s.Uri}", ex);
            }
        }
        if (degraded)
        {
            Health = ModuleHealth.Degraded;
            LastError = degradedErr;
        }
    }

    public void Render() { }

    public void Shutdown()
    {
        lock (_gate)
        {
            foreach (var s in _sources.Values)
            {
                try { s.Close(); s.Dispose(); }
                catch (Exception ex) { _logger.Warn($"[Media] Shutdown source failed: {s.Uri}: {ex.Message}"); }
            }
            _sources.Clear();
            _sourceLastAccess.Clear();
            PrimarySource = null;
        }
        _logger.Info("[Media] Shutdown");
    }

    /// <summary>
    /// Camera bus classes sharing the USB budget: kinect:* and webcam:*
    /// cannot stream simultaneously. NDI is network and never contends.
    /// </summary>
    public static string? CameraBusClass(string? mediaUri)
    {
        if (string.IsNullOrWhiteSpace(mediaUri)) return null;
        if (mediaUri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase)) return "kinect";
        if (mediaUri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase)) return "webcam";
        return null;
    }

    // Deterministic arbitration: the scene rebuild declares which camera
    // class owns the bus (topmost visible camera layer wins). Resolves of
    // the losing class return a transparent placeholder WITHOUT opening a
    // device and WITHOUT evicting — this is what stops the reopen ping-pong
    // (measured ~1 Hz flapping, ~34% CPU at idle) when a scene mixes
    // kinect:* and webcam:* layers.
    private string? _preferredCameraBus;

    /// <summary>Declare the winning camera bus class for upcoming resolves
    /// ("kinect"/"webcam"), or null when the scene has no camera layers.
    /// On change, cached sources of the losing class are closed so the
    /// device is truly released instead of streaming invisibly.</summary>
    public void SetPreferredCameraBus(string? busClass)
    {
        _preferredCameraBus = busClass;
        if (busClass == null) return;
        var losers = new List<(string Key, IMediaSource Src)>();
        lock (_gate)
        {
            foreach (var kv in _sources)
            {
                var cls = CameraBusClass(kv.Value.Uri);
                if (cls != null && cls != busClass)
                {
                    losers.Add((kv.Key, kv.Value));
                    _sources.Remove(kv.Key);
                    _sourceLastAccess.Remove(kv.Key);
                    if (ReferenceEquals(PrimarySource, kv.Value))
                        PrimarySource = _sources.Values.FirstOrDefault();
                }
            }
        }
        foreach (var (key, src) in losers)
        {
            try { src.Close(); } catch (Exception ex) { _logger.Warn($"[Media] bus-release close failed: {key}: {ex.Message}"); }
            try { src.Dispose(); } catch (Exception ex) { _logger.Warn($"[Media] bus-release dispose failed: {key}: {ex.Message}"); }
        }
        if (losers.Count > 0)
            _logger.Info($"[Media] camera bus -> '{busClass}': released {losers.Count} losing source(s)");
    }

    public IMediaSource Resolve(string uri)
    {
        // Projects store paths relative to the app directory so they survive a
        // build-config change or a clone on another machine (see
        // ProjectStore.ToPortableMediaPath). Resolve once, here: every media
        // source in the app is opened through this method.
        // Device URIs ("webcam:default", "webcam:EOS") are not file paths: they
        // must reach CreateSource untouched or they open as a bogus file.
        if (!uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) &&
            !uri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase) &&
            !uri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase))
            uri = ProjectStore.ResolveMediaPath(uri);
        var key = Normalize(uri);
        // Module power switch: a disabled Kinect must not open the bridge —
        // kinect:* layers saved in the project resolve to a placeholder
        // instead. Not cached: re-resolving after re-enable opens for real.
        if (uri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(KinectMediaSource.ParseMode(uri), "pointcloud3d-test", StringComparison.OrdinalIgnoreCase) &&
            KinectAllowed?.Invoke() == false)
        {
            var blocked = new MissingMediaSource(key, uri, _logger);
            try { blocked.Open(); } catch { }
            _logger.Info($"[Media] kinect blocked (module disabled): {uri}");
            return blocked;
        }
        var busCls = CameraBusClass(uri);
        if (busCls != null && _preferredCameraBus != null && busCls != _preferredCameraBus)
        {
            var off = new EmptyMediaSource($"cam-offline:{key}", uri);
            try { off.Open(); } catch { }
            return off;
        }
        IMediaSource result;
        List<IMediaSource>? evicted = null;
        lock (_gate)
        {
            evicted = EvictConflictingCameraSources(uri);
            if (_sources.TryGetValue(key, out var existing))
            {
                // LRU: atualiza timestamp de acesso
                _sourceLastAccess[key] = DateTime.UtcNow;
                result = existing;
            }
            else
            {
                // LRU: evicta sources menos recentemente usadas se acima do limite
                while (_sources.Count >= MaxCachedSources)
                {
                    var lruKey = _sourceLastAccess.OrderBy(kv => kv.Value).First().Key;
                    var lruSource = _sources[lruKey];
                    _sources.Remove(lruKey);
                    _sourceLastAccess.Remove(lruKey);
                    if (ReferenceEquals(PrimarySource, lruSource))
                        PrimarySource = _sources.Values.FirstOrDefault();
                    evicted ??= new List<IMediaSource>();
                    evicted.Add(lruSource);
                    _logger.Info($"[Media] LRU evict: {lruKey} (cache limit {MaxCachedSources})");
                }

                IMediaSource source = CreateSource(key, uri);
                if (uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) ||
                    uri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase))
                    DeviceClaimed?.Invoke(uri);
                try { source.Open(); }
                catch (Exception ex)
                {
                    _logger.Error($"[Media] Open failed: {uri}", ex);
                    source = new MissingMediaSource(key, uri, _logger);
                    try { source.Open(); } catch { }
                }

                // MF is the fast path for video. If this file cannot be decoded through
                // SourceReader, try the old WPF MediaPlayer path before giving up.
                if (source is MediaFoundationVideoSource && source.State == MediaSourceState.Faulted)
                {
                    _logger.Warn($"[Media] MF video failed, trying WPF fallback: {uri}");
                    var fallback = new VideoMediaSource(key, uri, _logger);
                    try
                    {
                        fallback.Open();
                        if (fallback.State != MediaSourceState.Faulted && fallback.State != MediaSourceState.Missing)
                        {
                            source.Dispose();
                            source = fallback;
                        }
                        else
                        {
                            _logger.Warn($"[Media] WPF video fallback unavailable: {fallback.LastError}");
                            fallback.Dispose();
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.Warn($"[Media] WPF video fallback failed: {ex.Message}");
                        fallback.Dispose();
                    }
                }

                _sources[key] = source;
                _sourceLastAccess[key] = DateTime.UtcNow;
                PrimarySource ??= source;
                result = source;
            }
        }
        // Close outside the gate: WebcamMediaSource.Close can block up to
        // ~500ms on StopAsync, and Update() also takes _gate every frame.
        if (evicted != null)
        {
            foreach (var s in evicted)
            {
                try { s.Close(); } catch { }
                try { s.Dispose(); } catch { }
            }
        }
        return result;
    }

    /// <summary>
    /// USB camera exclusivity (validated 2026-12-10 on the reference host):
    /// webcam:* and kinect:* share the same USB power/bandwidth budget —
    /// simultaneous streams trigger E_NUI_NOTPOWERED and the Kinect 1473
    /// shuts itself down. Arbitration = last demand wins: resolving one
    /// class evicts cached sources of the other. Scene rebuilds re-resolve
    /// the active scene's layers, so the visible scene keeps the budget.
    /// Sources already handed to layers keep a dead reference (frozen last
    /// frame) until the next rebuild — by design, no mid-show swap.
    /// Caller must hold _gate; returned sources are already removed from
    /// _sources and must be closed by the caller outside the gate.
    /// </summary>
    private List<IMediaSource>? EvictConflictingCameraSources(string uri)
    {
        var wantKinect = uri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase);
        var wantWebcam = uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase);
        if (!wantKinect && !wantWebcam) return null;

        var victims = new List<IMediaSource>();
        var keys = new List<string>();
        foreach (var kv in _sources)
        {
            var isKinect = kv.Key.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase);
            var isWebcam = kv.Key.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase);
            if ((wantKinect && isWebcam) || (wantWebcam && isKinect))
            {
                keys.Add(kv.Key);
                victims.Add(kv.Value);
            }
        }
        if (victims.Count == 0) return null;

        foreach (var k in keys) _sources.Remove(k);
        if (PrimarySource != null && victims.Any(v => ReferenceEquals(v, PrimarySource)))
            PrimarySource = _sources.Values.FirstOrDefault();
        _logger.Warn($"[Media] USB arbitration: '{uri}' wins — releasing {victims.Count} conflicting camera source(s): {string.Join(", ", victims.Select(v => v.Uri))}");
        return victims;
    }

    /// <summary>
    /// Invoked inside Resolve right before a device source (webcam:*/kinect:*)
    /// is opened — the shell wires this to suspend the Kinect skeleton bridge
    /// so it releases the USB budget BEFORE the camera starts streaming,
    /// instead of overlapping for a frame. Argument is the device URI.
    /// </summary>
    public Action<string>? DeviceClaimed { get; set; }

    /// <summary>
    /// Wired by the shell to the project kinect.enabled flag: when it returns
    /// false, Resolve("kinect:*") yields a placeholder instead of opening the
    /// sensor — the master OFF switch that hands the device back to Windows.
    /// </summary>
    public Func<bool>? KinectAllowed { get; set; }

    /// <summary>
    /// True while any webcam:* or kinect:* source is cached. The Kinect
    /// skeleton bridge polls this and yields the USB budget whenever a
    /// visual camera source exists (they cannot stream simultaneously —
    /// validated E_NUI_NOTPOWERED, 2026-12-10).
    /// </summary>
    public bool HasCameraDeviceSources()
    {
        lock (_gate)
        {
            foreach (var key in _sources.Keys)
                if (key.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) ||
                    key.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
    }

    public void SetPrimary(string uri)
    {
        var src = Resolve(uri);
        lock (_gate) { PrimarySource = src; }
        _logger.Info($"[Media] Primary set: {uri}");
    }

    /// <summary>
    /// Truly stops a source (e.g. the webcam): removes it from the cache and
    /// closes/disposes it, so the physical device is released (camera light
    /// off). Resolving the same uri again later creates and opens a fresh
    /// source — that is the ON path. Returns false when nothing was cached.
    /// </summary>
    public bool Release(string uri)
    {
        if (string.IsNullOrWhiteSpace(uri)) return false;
        if (!uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase) &&
            !uri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase) &&
            !uri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase))
            uri = ProjectStore.ResolveMediaPath(uri);
        var key = Normalize(uri);
        IMediaSource? src = null;
        lock (_gate)
        {
            if (_sources.TryGetValue(key, out var found))
            {
                src = found;
                _sources.Remove(key);
                _sourceLastAccess.Remove(key);
                if (ReferenceEquals(PrimarySource, src))
                    PrimarySource = _sources.Values.FirstOrDefault();
            }
        }
        if (src == null) return false;
        try { src.Close(); }
        catch (Exception ex) { _logger.Warn($"[Media] Release close failed: {uri}: {ex.Message}"); }
        try { src.Dispose(); }
        catch (Exception ex) { _logger.Warn($"[Media] Release dispose failed: {uri}: {ex.Message}"); }
        _logger.Info($"[Media] Released (device stopped): {uri}");
        return true;
    }

    /// <summary>
    /// Releases every cached kinect:* source — called when the Kinect module
    /// power switch goes OFF so live layers stop streaming and the USB budget
    /// is freed immediately (not just on the next scene rebuild).
    /// </summary>
    public int ReleaseKinectSources()
    {
        var victims = new List<(string key, IMediaSource src)>();
        lock (_gate)
        {
            foreach (var kv in _sources)
                if (kv.Key.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase))
                    victims.Add((kv.Key, kv.Value));
            foreach (var v in victims)
            {
                _sources.Remove(v.key);
                _sourceLastAccess.Remove(v.key);
            }
            if (PrimarySource != null && victims.Any(v => ReferenceEquals(v.src, PrimarySource)))
                PrimarySource = _sources.Values.FirstOrDefault();
        }
        foreach (var v in victims)
        {
            try { v.src.Close(); }
            catch (Exception ex) { _logger.Warn($"[Media] kinect release close failed: {v.key}: {ex.Message}"); }
            try { v.src.Dispose(); }
            catch (Exception ex) { _logger.Warn($"[Media] kinect release dispose failed: {v.key}: {ex.Message}"); }
        }
        if (victims.Count > 0)
            _logger.Info($"[Media] Kinect disabled — released {victims.Count} kinect source(s)");
        return victims.Count;
    }

    private IMediaSource CreateSource(string key, string uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
            return new MissingMediaSource(key, uri ?? "", _logger);

        if (uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase))
        {
            return new WebcamMediaSource(key, uri, _logger);
        }

        if (uri.StartsWith("ndi:", StringComparison.OrdinalIgnoreCase))
        {
            var ndi = new NdiMediaSource(key, uri, _logger);
            ndi.PcmReady += (pcm, rate) => PcmSink?.Invoke(pcm, rate);
            return ndi;
        }

        if (uri.StartsWith("kinect:", StringComparison.OrdinalIgnoreCase))
        {
            var kin = new KinectMediaSource(key, uri, _logger);
            kin.PcmReady += (pcm, rate) => PcmSink?.Invoke(pcm, rate);
            return kin;
        }

        var ext = Path.GetExtension(uri);
        var isFile = LooksLikeFile(uri);
        if (isFile && !File.Exists(uri))
            return new MissingMediaSource(key, uri, _logger);

        if (ImageExts.Contains(ext))
            return new ImageMediaSource(key, uri, _logger);

        if (VideoExts.Contains(ext))
        {
            return new MediaFoundationVideoSource(key, uri, _logger);
        }

        if (isFile)
        {
            _logger.Warn($"[Media] Unsupported media type, placeholder: {uri}");
            return new MissingMediaSource(key, uri, _logger);
        }

        return new MissingMediaSource(key, uri, _logger);
    }

    private static string Normalize(string uri) => (uri ?? string.Empty).Trim();

    private static bool LooksLikeFile(string uri)
    {
        if (uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase)) return false;
        if (uri.Contains("://", StringComparison.Ordinal)) return false;
        return Path.HasExtension(uri) || Path.IsPathRooted(uri) || uri.Contains('\\') || uri.Contains('/');
    }
}
