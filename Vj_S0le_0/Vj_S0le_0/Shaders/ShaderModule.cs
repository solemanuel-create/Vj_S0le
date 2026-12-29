using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vj_S0le_0.Core;
using Vj_S0le_0.Project;

namespace Vj_S0le_0.Shaders;

/// <summary>
/// Shader library and state. Holds the parsed sources and settings; the GL
/// objects live in RenderModule because the context is only current there.
/// Plain GLSL fragment files (.fs/.frag/.glsl) receive the u_* contract;
/// ISF files get their header JSON parsed and TIME/RENDERSIZE/scalar inputs
/// declared through a prologue.
/// </summary>
public sealed class ShaderModule : IModule
{
    private static readonly string[] Extensions = { ".fs", ".frag", ".glsl", ".isf" };

    // Nomes antigos da biblioteca que continuam resolvendo depois de
    // renomeacoes (projetos salvos, CLI --shader, celulas de wall, layer fx).
    private static readonly (string Old, string Current)[] LegacyFileAliases =
    {
        ("depth-fog.fs", "audio-spectrum.fs"),
    };

    /// <summary>Maps a legacy library file name to its current file; any
    /// unknown name is returned unchanged.</summary>
    public static string ResolveFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return fileName ?? "";
        foreach (var (old, current) in LegacyFileAliases)
            if (string.Equals(fileName, old, StringComparison.OrdinalIgnoreCase))
                return current;
        return fileName;
    }

    public ShaderEntry? FindByFile(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        var resolved = ResolveFileName(fileName);
        foreach (var entry in _entries)
            if (entry.FileName.Equals(resolved, StringComparison.OrdinalIgnoreCase))
                return entry;
        return null;
    }

    public sealed class InputBinding
    {
        public string Name = "";
        /// <summary>GLSL type: float, int or bool.</summary>
        public string Type = "float";
        public float Value;
    }

    public sealed class ShaderEntry
    {
        public string Name = "";
        /// <summary>Path relative to the library root, with forward slashes.</summary>
        public string FileName = "";
        public string Path = "";
        public DateTime Stamp;
        public bool IsIsf;
        public string Category = "";
        public string Source = "";
        public string? ParseError;
        public bool CompileOk;
        public string CompileLog = "";
        public readonly List<InputBinding> Inputs = new();
    }

    private readonly ProjectModule _project;
    private readonly ILogger _logger;
    private readonly string? _importSpec;
    private readonly bool _forceEnable;
    private readonly List<ShaderEntry> _entries = new();
    private ShaderEntry? _active;
    private List<(string FileName, DateTime Stamp)> _libraryStamps = new();
    private DateTime _lastDirStamp;
    private double _pollAccum;

    public string Directory { get; }
    public IReadOnlyList<ShaderEntry> Entries => _entries;
    public ShaderEntry? Active => _active;
    public string? ActiveName => _active?.Name;
    public string? ActiveFile => _active?.FileName;
    public string? ActiveSource => _active?.Source;
    public string? ActiveParseError => _active?.ParseError;
    public IReadOnlyList<InputBinding> ActiveInputs =>
        (IReadOnlyList<InputBinding>?)_active?.Inputs ?? Array.Empty<InputBinding>();
    public bool ActiveCompiled => _active?.CompileOk ?? false;
    public string ActiveLog => _active?.CompileLog ?? "";
    public bool Enabled => Settings.Enabled;

    /// <summary>Bumped whenever the active source changes; Render compiles on mismatch.</summary>
    public int Revision { get; private set; }

    public ShaderSettings Settings => _project.Current.Shader;

    public ShaderModule(ProjectModule project, ILogger logger,
        string? directoryOverride = null, string? importSpec = null, bool forceEnable = false)
    {
        _project = project;
        _logger = logger;
        _importSpec = importSpec;
        _forceEnable = forceEnable;
        Directory = directoryOverride ?? System.IO.Path.Combine(AppContext.BaseDirectory, "shaders");
    }

    /// <summary>Host-wired hook fired whenever a shader turns on. The
    /// generative layer underneath is never visible (opaque fullscreen
    /// quad), so the host keeps the two FX layers exclusive — o que se
    /// liga é o que se vê.</summary>
    public Action? DisableExclusivePeer { get; set; }

    public void Initialize()
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            if (!string.IsNullOrWhiteSpace(_importSpec)) Import(_importSpec!);
            ReloadLibrary();

            if (_forceEnable && !Settings.Enabled)
            {
                Settings.Enabled = true;
                DisableExclusivePeer?.Invoke();
                _project.MarkDirty("shader");
            }

            if (Settings.Enabled)
            {
                if (!TrySelectByFile(Settings.File, activateOnly: true))
                {
                    if (_entries.Count > 0) TrySelectByFile(_entries[0].FileName, activateOnly: false);
                    else
                    {
                        Settings.Enabled = false;
                        _logger.Warn($"[Shader] enabled but library is empty: {Directory}");
                    }
                }
            }
            _logger.Info($"[Shader] library entries={_entries.Count} dir={Directory}"
                + (_active != null ? $" active={_active.FileName}" : " active=none"));
        }
        catch (Exception ex)
        {
            Health = ModuleHealth.Faulted;
            LastError = ex.Message;
            _logger.Error("[Shader] initialize failed", ex);
        }
    }

    private void Import(string spec)
    {
        if (File.Exists(spec))
        {
            var fileName = System.IO.Path.GetFileName(spec);
            var dest = System.IO.Path.Combine(Directory, fileName);
            if (!string.Equals(System.IO.Path.GetFullPath(spec), System.IO.Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                File.Copy(spec, dest, overwrite: true);
            Settings.File = fileName;
            Settings.Enabled = true;
            _project.MarkDirty("shader-import");
            _logger.Info($"[Shader] imported {spec} -> {dest}");
        }
        else
        {
            Settings.File = spec;
            Settings.Enabled = true;
            _project.MarkDirty("shader-import");
            _logger.Info($"[Shader] import spec is not a file, selecting from library: {spec}");
        }
    }

    public void ReloadLibrary()
    {
        var activeFile = _active?.FileName;
        _entries.Clear();
        _libraryStamps = ScanStamps();
        foreach (var (relative, stamp) in _libraryStamps)
        {
            var full = System.IO.Path.Combine(Directory, relative.Replace('/', System.IO.Path.DirectorySeparatorChar));
            var entry = LoadEntry(full, relative);
            entry.Stamp = stamp;
            _entries.Add(entry);
            if (entry.ParseError != null)
                _logger.Warn($"[Shader] parse failed {relative}: {entry.ParseError}");
        }
        _lastDirStamp = System.IO.Directory.GetLastWriteTimeUtc(Directory);

        _active = null;
        if (!string.IsNullOrWhiteSpace(activeFile))
        {
            var again = _entries.FirstOrDefault(e => e.FileName.Equals(activeFile, StringComparison.OrdinalIgnoreCase));
            if (again != null)
            {
                _active = again;
                Revision++;
                _logger.Info($"[Shader] hot reload active={again.FileName}");
            }
        }
    }

    private List<(string FileName, DateTime Stamp)> ScanStamps()
    {
        var result = new List<(string FileName, DateTime Stamp)>();
        foreach (var file in System.IO.Directory.GetFiles(Directory, "*", SearchOption.AllDirectories))
        {
            if (!Extensions.Contains(System.IO.Path.GetExtension(file).ToLowerInvariant())) continue;
            var relative = System.IO.Path.GetRelativePath(Directory, file).Replace('\\', '/');
            result.Add((relative, File.GetLastWriteTimeUtc(file)));
        }
        result.Sort((a, b) => string.Compare(a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase));
        return result;
    }

    private ShaderEntry LoadEntry(string path, string relativeName)
    {
        var entry = new ShaderEntry
        {
            FileName = relativeName,
            Name = System.IO.Path.GetFileNameWithoutExtension(relativeName),
            Path = path,
            Category = "Generator"
        };

        try
        {
            var text = File.ReadAllText(path).TrimStart('\uFEFF');
            entry.IsIsf = System.IO.Path.GetExtension(path).Equals(".isf", StringComparison.OrdinalIgnoreCase)
                || LooksLikeIsfHeader(text);

            if (entry.IsIsf)
            {
                if (!TryParseIsf(text, entry))
                    entry.Source = "";
            }
            else
            {
                entry.Source = text;
            }
        }
        catch (Exception ex)
        {
            entry.ParseError = ex.Message;
        }
        return entry;
    }

    private static bool LooksLikeIsfHeader(string text)
    {
        if (!text.StartsWith("/*", StringComparison.Ordinal)) return false;
        var end = text.IndexOf("*/", StringComparison.Ordinal);
        if (end < 0) return false;
        var header = text.Substring(0, end);
        return header.Contains("\"DESCRIPTION\"") || header.Contains("\"INPUTS\"") || header.Contains("\"CATEGORY\"");
    }

    private bool TryParseIsf(string text, ShaderEntry entry)
    {
        if (!text.StartsWith("/*", StringComparison.Ordinal))
        {
            entry.ParseError = "ISF header missing (/* ... */)";
            return false;
        }
        var end = text.IndexOf("*/", StringComparison.Ordinal);
        if (end < 0)
        {
            entry.ParseError = "ISF header not closed";
            return false;
        }

        var header = text.Substring(2, end - 2).Trim();
        var body = text.Substring(end + 2).TrimStart();
        var description = "";
        var category = "Generator";
        try
        {
            using var json = JsonDocument.Parse(header);
            var root = json.RootElement;
            if (root.TryGetProperty("DESCRIPTION", out var d) && d.ValueKind == JsonValueKind.String)
                description = d.GetString() ?? "";
            if (root.TryGetProperty("CATEGORY", out var c) && c.ValueKind == JsonValueKind.String)
                category = c.GetString() ?? "Generator";

            if (root.TryGetProperty("INPUTS", out var inputs) && inputs.ValueKind == JsonValueKind.Array)
            {
                foreach (var input in inputs.EnumerateArray())
                {
                    var type = input.TryGetProperty("TYPE", out var t) ? (t.GetString() ?? "float") : "float";
                    var name = input.TryGetProperty("NAME", out var n) ? (n.GetString() ?? "") : "";
                    var lower = type.ToLowerInvariant();
                    if (lower.Contains("image") || lower.Contains("audio"))
                    {
                        entry.ParseError = $"input '{name}' is {type}; only generators with scalar inputs are supported";
                        entry.Category = category;
                        return false;
                    }
                    if (lower.StartsWith("color") || lower.StartsWith("point") || lower.StartsWith("vec") || lower == "matrix")
                    {
                        entry.ParseError = $"input '{name}' is {type}; only float/bool/long are supported";
                        entry.Category = category;
                        return false;
                    }
                    var gslType = lower == "bool" ? "bool" : lower == "long" || lower == "int" ? "int" : "float";
                    var value = input.TryGetProperty("DEFAULT", out var dv) && dv.ValueKind == JsonValueKind.Number
                        ? (float)dv.GetDouble()
                        : 0f;
                    entry.Inputs.Add(new InputBinding
                    {
                        Name = SanitizeIdentifier(name),
                        Type = gslType,
                        Value = value
                    });
                }
            }
        }
        catch (JsonException ex)
        {
            entry.ParseError = "ISF header JSON: " + ex.Message;
            return false;
        }

        var isGenerator = string.IsNullOrWhiteSpace(category)
            || category.Equals("Generator", StringComparison.OrdinalIgnoreCase);
        entry.Category = category;
        if (!isGenerator)
        {
            entry.ParseError = $"category '{category}' needs an input image; only generators are supported";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(description)) entry.Name = description;
        entry.Source = BuildIsfSource(entry, body);
        return true;
    }

    private static string BuildIsfSource(ShaderEntry entry, string body)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("#version 120");
        sb.AppendLine("uniform float TIME;");
        sb.AppendLine("uniform vec2 RENDERSIZE;");
        sb.AppendLine("uniform vec4 DATE;");
        sb.AppendLine("uniform float PASSINDEX;");
        sb.AppendLine("uniform float u_alpha;");
        foreach (var input in entry.Inputs)
            sb.AppendLine($"uniform {input.Type} {input.Name};");
        sb.AppendLine(body);
        return sb.ToString();
    }

    private static string SanitizeIdentifier(string name)
    {
        var chars = new System.Text.StringBuilder();
        foreach (var ch in name)
        {
            if (char.IsLetterOrDigit(ch) || ch == '_') chars.Append(ch);
            else chars.Append('_');
        }
        if (chars.Length == 0 || char.IsDigit(chars[0])) chars.Insert(0, 'u');
        return chars.ToString();
    }

    public bool SelectByFile(string fileName) =>
        TrySelectByFile(fileName, activateOnly: false);

    private bool TrySelectByFile(string? fileName, bool activateOnly)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return false;
        var entry = FindByFile(fileName)
            ?? _entries.FirstOrDefault(e => e.Name.Equals(fileName, StringComparison.OrdinalIgnoreCase))
            ?? _entries.FirstOrDefault(e =>
                System.IO.Path.GetFileName(e.FileName).Equals(fileName, StringComparison.OrdinalIgnoreCase));
        if (entry == null) return false;
        if (entry.ParseError != null)
        {
            _logger.Warn($"[Shader] cannot activate {entry.FileName}: {entry.ParseError}");
            return false;
        }
        Activate(entry, persist: !activateOnly);
        return true;
    }

    public bool SelectIndex(int index)
    {
        if (index < 0 || index >= _entries.Count) return false;
        var entry = _entries[index];
        if (entry.ParseError != null) return false;
        Activate(entry, persist: true);
        return true;
    }

    private void Activate(ShaderEntry entry, bool persist)
    {
        _active = entry;
        entry.CompileOk = false;
        entry.CompileLog = "";
        Revision++;
        if (persist)
        {
            Settings.File = entry.FileName;
            Settings.Enabled = true;
            DisableExclusivePeer?.Invoke();
            _project.MarkDirty("shader");
        }
        _logger.Info($"[Shader] active={entry.FileName} name=\"{entry.Name}\" isf={entry.IsIsf}"
            + $" category={entry.Category} inputs={entry.Inputs.Count}");
    }

    public void SetEnabled(bool enabled, bool markDirty = true)
    {
        if (enabled) DisableExclusivePeer?.Invoke();
        Settings.Enabled = enabled;
        if (markDirty) _project.MarkDirty("shader");
        if (enabled && _active == null && _entries.Count > 0)
            TrySelectByFile(Settings.File, activateOnly: true);
    }

    /// <summary>Cycles entry 1..N -> off -> entry 1..N (rodada completa).
    /// Off/sem ativo recomeça do primeiro shader válido — NÃO de
    /// Settings.File: preferir o arquivo persistido prendia o ciclo no
    /// último item da lista quando ele era o ativo (bug "S só alterna
    /// video-pointcloud"). Entries com ParseError são pulados.</summary>
    public string Cycle()
    {
        if (_entries.Count == 0)
            return $"sem shaders em {Directory}";

        var index = _active != null ? _entries.IndexOf(_active) : -1;

        if (!Enabled || index < 0)
        {
            var first = _entries.FirstOrDefault(e => e.ParseError == null);
            if (first == null)
            {
                Settings.Enabled = false;
                _project.MarkDirty("shader");
                Revision++;
                _logger.Info("[Shader] off (nenhum shader válido na biblioteca)");
                return "shader off (nenhum válido na biblioteca)";
            }
            Activate(first, persist: true);
            return $"shader on {first.FileName} ({_entries.Count} na lib)";
        }

        for (var i = index + 1; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            if (entry.ParseError != null) continue;
            Activate(entry, persist: true);
            return $"shader {entry.FileName}";
        }

        Settings.Enabled = false;
        _project.MarkDirty("shader");
        Revision++;
        _logger.Info("[Shader] off");
        return "shader off";
    }

    /// <summary>Called from Render after compiling the active source.</summary>
    public void SetCompileResult(bool ok, string log)
    {
        if (_active == null) return;
        _active.CompileOk = ok;
        _active.CompileLog = log ?? "";
        if (ok)
        {
            Health = ModuleHealth.Healthy;
            _logger.Info($"[Shader] compile ok {_active.FileName}");
        }
        else
        {
            Health = ModuleHealth.Degraded;
            LastError = log;
            _logger.Warn($"[Shader] compile failed {_active.FileName}: {log}");
        }
    }

    public string Name => "Shader";
    public ModuleHealth Health { get; private set; } = ModuleHealth.Healthy;
    public string? LastError { get; private set; }
    public bool SimulateFailure { get; set; }

    public void Update(double deltaTime)
    {
        _pollAccum += deltaTime;
        if (_pollAccum < 1.0) return;
        _pollAccum = 0;

        try
        {
            var stamps = ScanStamps();
            var dirStamp = System.IO.Directory.GetLastWriteTimeUtc(Directory);
            var changed = dirStamp != _lastDirStamp || stamps.Count != _libraryStamps.Count;
            if (!changed)
            {
                for (var i = 0; i < stamps.Count; i++)
                {
                    if (!stamps[i].FileName.Equals(_libraryStamps[i].FileName, StringComparison.OrdinalIgnoreCase)
                        || stamps[i].Stamp != _libraryStamps[i].Stamp)
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (changed)
            {
                ReloadLibrary();
                _logger.Info($"[Shader] library reloaded entries={_entries.Count} active={_active?.FileName ?? "none"}");
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"[Shader] hot reload poll failed: {ex.Message}");
        }
    }

    public void Render() { }

    public void Shutdown()
    {
        _logger.Info($"[Shader] shutdown entries={_entries.Count} active={_active?.FileName ?? "none"}");
    }
}
