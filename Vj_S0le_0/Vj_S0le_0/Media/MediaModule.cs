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

    public string Name => "Media";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }
    public IReadOnlyDictionary<string, IMediaSource> Sources => _sources;

    public MediaModule(ILogger logger)
    {
        _logger = logger;
    }

    public void Initialize()
    {
        try
        {
            // Phase 3 scaffold: no real codecs yet; ensure module lifecycle is stable.
            Health = ModuleHealth.Healthy;
            _logger.Info("[Media] Ready (scaffold). Supported targets: png/jpg/mp4/webm/webcam (pending implementation).");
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
        }
        _logger.Info("[Media] Shutdown");
    }

    public IMediaSource Resolve(string uri)
    {
        var key = Normalize(uri);
        lock (_gate)
        {
            if (_sources.TryGetValue(key, out var existing)) return existing;

            IMediaSource source;
            if (string.IsNullOrWhiteSpace(uri))
            {
                source = new MissingMediaSource(key, uri ?? "", _logger);
            }
            else if (LooksLikeFile(uri) && !File.Exists(uri))
            {
                source = new MissingMediaSource(key, uri, _logger);
            }
            else
            {
                // Placeholder until FFmpeg/MediaFoundation/webcam backends are wired.
                source = new MissingMediaSource(key, uri, _logger);
                _logger.Warn($"[Media] Backend not implemented yet, using placeholder: {uri}");
            }

            try { source.Open(); }
            catch (Exception ex)
            {
                _logger.Error($"[Media] Open failed: {uri}", ex);
            }

            _sources[key] = source;
            return source;
        }
    }

    private static string Normalize(string uri) => (uri ?? string.Empty).Trim();

    private static bool LooksLikeFile(string uri)
    {
        if (uri.StartsWith("webcam:", StringComparison.OrdinalIgnoreCase)) return false;
        if (uri.Contains("://", StringComparison.Ordinal)) return false;
        return Path.HasExtension(uri) || Path.IsPathRooted(uri) || uri.Contains('\\') || uri.Contains('/');
    }
}
