using System;
using System.Collections.Generic;
using System.IO;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Media;

public sealed class MediaModule : IModule
{
    private readonly ILogger _logger;
    private readonly Dictionary<string, IMediaSource> _sources = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();
    private static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".bmp" };
    private static readonly HashSet<string> VideoExts = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".webm", ".mov", ".avi" };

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
        lock (_gate)
        {
            foreach (var s in _sources.Values)
            {
                try { s.Update(deltaTime); }
                catch (Exception ex)
                {
                    Health = ModuleHealth.Degraded;
                    LastError = ex.Message;
                    _logger.Error($"[Media] Update failed: {s.Uri}", ex);
                }
            }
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
            PrimarySource = null;
        }
        _logger.Info("[Media] Shutdown");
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
        lock (_gate)
        {
            if (_sources.TryGetValue(key, out var existing)) return existing;

            IMediaSource source = CreateSource(key, uri);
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
            PrimarySource ??= source;
            return source;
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
