using System;
using System.IO;

namespace Vj_S0le_0.Core;

public interface ILogger
{
    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? ex = null);
    void Debug(string message);
}

public sealed class FileLogger : ILogger, IDisposable
{
    private readonly object _lock = new();
    private readonly StreamWriter _writer;
    public string LogPath { get; }

    public FileLogger(string logDir)
    {
        Directory.CreateDirectory(logDir);
        LogPath = Path.Combine(logDir, $"session-{DateTime.Now:yyyyMMdd-HHmmss}.log");
        _writer = new StreamWriter(new FileStream(LogPath, FileMode.Create, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
    }

    public void Info(string m) => Write("INFO", m);
    public void Warn(string m) => Write("WARN", m);
    public void Error(string m, Exception? ex = null) => Write("ERROR", ex == null ? m : $"{m}: {ex}");
    public void Debug(string m) => Write("DEBUG", m);

    private void Write(string level, string message)
    {
        var line = $"{DateTime.Now:O} [{level}] {message}";
        lock (_lock)
        {
            _writer.WriteLine(line);
        }
        Console.WriteLine(line);
    }

    public void Dispose()
    {
        lock (_lock) { _writer.Dispose(); }
    }
}
