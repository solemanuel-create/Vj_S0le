using System;
using System.Collections.Generic;
using System.IO;
using Vj_S0le_0.Core;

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

    public MediaModule(ILogger logger)
    {
        _logger = logger;
    }

    public void Initialize()
    {
        try
        {
            Health = ModuleHealth.Healthy;
            _logger.Info("[Media] Ready. Images: png/jpg/jpeg/bmp. Video/webcam: placeholder (pending backend).");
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

    private IMediaSource CreateSource(string key, string uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
            return new MissingMediaSource(key, uri ?? "", _logger);

        if (uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase))
        {
            _logger.Warn($"[Media] Webcam backend pending, placeholder: {uri}");
            return new MissingMediaSource(key, uri, _logger);
        }

        var ext = Path.GetExtension(uri);
        var isFile = LooksLikeFile(uri);
        if (isFile && !File.Exists(uri))
            return new MissingMediaSource(key, uri, _logger);

        if (ImageExts.Contains(ext))
            return new ImageMediaSource(key, uri, _logger);

        if (VideoExts.Contains(ext))
        {
            _logger.Warn($"[Media] Video backend pending, placeholder: {uri}");
            return new MissingMediaSource(key, uri, _logger);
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
