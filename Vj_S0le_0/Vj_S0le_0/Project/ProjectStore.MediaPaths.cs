using System;
using System.IO;
using System.Linq;
using System.Text;
using Vj_S0le_0.Core;
using Vj_S0le_0.Generative;

namespace Vj_S0le_0.Project;


public sealed partial class ProjectStore
{
    /// Rewrites media paths that point inside the application directory to
    /// forward-slash paths relative to it. Without this a project file captures
    /// absolute build-directory paths (…/bin/Debug/…/media/clip.mp4), so the same
    /// project breaks when the build moves to Release, when the repo is cloned
    /// elsewhere, or when it is opened on another machine (video art projects are
    /// meant to travel). Relative paths resolve against
    /// <see cref="AppContext.BaseDirectory"/> through <see cref="ResolveMediaPath"/>.
    /// Only paths under the app directory are rewritten: media that lives elsewhere
    /// stays absolute, because it genuinely cannot be made portable.
    /// </summary>
    private static void NormalizeMediaPaths(ProjectDocument doc, List<string> fixes)
    {
        if (doc.Wall?.Sources != null)
            for (var i = 0; i < doc.Wall.Sources.Count; i++)
                doc.Wall.Sources[i] = ToPortableMediaPath(doc.Wall.Sources[i]);
        foreach (var scene in doc.Scenes ?? new List<SceneData>())
        {
            if (scene.Layers == null) continue;
            foreach (var layer in scene.Layers)
            {
                if (layer == null) continue;
                var before = layer.MediaUri;
                var after = ToPortableMediaPath(before);
                if (string.Equals(before, after, StringComparison.Ordinal)) continue;
                layer.MediaUri = after;
                fixes.Add($"layer.{layer.Name}.media_uri -> {after}");
            }
        }
    }

    /// <summary>Build-output path separators that precede a configuration directory.</summary>
    private static readonly string[] BinMarkers = { "\\bin\\", "/bin/" };

    /// <summary>Makes an absolute path under the app directory relative; returns it unchanged otherwise.</summary>
    public static string ToPortableMediaPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        if (!Path.IsPathFullyQualified(path)) return path;
        try
        {
            var full = Path.GetFullPath(path);

            // Current build: the path is directly under the app directory.
            var baseDir = Path.GetFullPath(AppContext.BaseDirectory);
            if (full.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
            {
                var rel = Path.GetRelativePath(baseDir, full);
                if (!rel.StartsWith("..", StringComparison.Ordinal)) return rel.Replace('\\', '/');
            }

            // Sibling build: a project saved by Debug then opened from Release (or
            // the reverse) carries .../bin/<Config>/<TFM>/media/... Detach from the
            // app root above "bin" so the path becomes portable again instead of
            // silently surviving as an absolute path that only works on this box.
            foreach (var marker in BinMarkers)
            {
                var i = full.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (i <= 0) continue;
                // The app root is the directory that owns "bin": the build output
                // lives below it, source folders beside it. Requiring that shape
                // keeps an unrelated .../bin/... path from being rewritten.
                var appRoot = full[..i];
                if (!Directory.Exists(Path.Combine(appRoot, "bin"))) continue;
                var rel = Path.GetRelativePath(appRoot, full).Replace('\\', '/');
                if (rel.StartsWith("..", StringComparison.Ordinal)) continue;
                // A sibling-build path still resolves correctly only if it
                // collapses to the shared media root — "bin/<Config>/..." would
                // re-anchor under the current build's BaseDirectory and break.
                var mi = rel.IndexOf("/media/", StringComparison.OrdinalIgnoreCase);
                return mi >= 0 ? rel[(mi + 1)..] : rel;
            }

            return path;
        }
        catch
        {
            return path;
        }
    }

    /// <summary>Resolves a stored media path: relative paths are anchored to the app directory.</summary>
    public static string ResolveMediaPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        return Path.IsPathFullyQualified(path)
            ? path
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));
    }
}

/// <summary>Result of a save → reopen → compare cycle.</summary>
public sealed record ProjectRoundTripResult(
    bool Ok,
    string ExpectedFingerprint,
    string ActualFingerprint,
    string Path);
