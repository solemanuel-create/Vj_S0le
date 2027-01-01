using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Vj_S0le_0.Core;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Cobertura dos componentes de Core sem testes proprios: FrameTimer,
/// FileLogger, ModuleManager e TimerResolution.
/// </summary>
public class CoreComponentsTests
{
    // ---------- FrameTimer ----------

    [Fact]
    public void FrameTimer_ReportsFps_AfterIntervalAndResetsCounters()
    {
        var timer = new FrameTimer(0.02);
        var reported = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 200 && reported < 3)
        {
            if (timer.Tick()) reported++;
            Thread.Sleep(5);
        }
        Assert.True(reported >= 3, "FrameTimer nao reportou FPS no intervalo");
        Assert.True(timer.Fps > 0, "Fps deve ser positivo apos report");
        Assert.InRange(timer.DeltaTime, 0.0, 0.25);
    }

    [Fact]
    public void FrameTimer_ClampsLongStallToQuarterSecond()
    {
        var timer = new FrameTimer(1.0);
        Thread.Sleep(300);
        Assert.False(timer.Tick());
        Assert.Equal(0.25, timer.DeltaTime);
    }

    [Fact]
    public void FrameTimer_ZeroInterval_ReportsOnEveryTick()
    {
        var timer = new FrameTimer(0.0);
        Assert.True(timer.Tick());
        Assert.True(timer.Tick());
        Assert.True(timer.Fps >= 0);
        Assert.InRange(timer.DeltaTime, 0.0, 0.25);
    }

    // ---------- FileLogger ----------

    [Fact]
    public void FileLogger_WritesTimestampedLevelLines_AndCreatesLogDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vjtest", "core_logger_" + Guid.NewGuid().ToString("N"));
        try
        {
            var logPath = "";
            using (var logger = new FileLogger(dir))
            {
                logPath = logger.LogPath;
                Assert.StartsWith("session-", Path.GetFileName(logPath));
                Assert.EndsWith(".log", logPath);
                logger.Info("hello-info");
                logger.Warn("hello-warn");
                logger.Debug("hello-debug");
                logger.Error("hello-error");
                logger.Error("hello-with-ex", new InvalidOperationException("boom"));

                Assert.True(File.Exists(logPath));
            }
            // O writer segura Write access (FileShare.Read), entao a leitura
            // completa so acontece apos o Dispose.
            var text = File.ReadAllText(logPath);
            Assert.Matches(new Regex(@"\d{4}-\d{2}-\d{2}T\S+ \[INFO\] hello-info"), text);
            Assert.Contains("[WARN] hello-warn", text);
            Assert.Contains("[DEBUG] hello-debug", text);
            Assert.Contains("[ERROR] hello-error", text);
            Assert.Contains("[ERROR] hello-with-ex: System.InvalidOperationException: boom", text);
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void FileLogger_DisposeIsIdempotent()
    {
        var dir = Path.Combine(Path.GetTempPath(), "vjtest", "core_logger_dispose_" + Guid.NewGuid().ToString("N"));
        try
        {
            var logger = new FileLogger(dir);
            logger.Info("once");
            logger.Dispose();
            logger.Dispose(); // StreamWriter.Dispose e' idempotente
            Assert.Contains("once", File.ReadAllText(logger.LogPath));
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    // ---------- ModuleManager ----------

    private sealed class FakeModule : IModule
    {
        public string Name { get; }
        public ModuleHealth Health { get; set; } = ModuleHealth.Healthy;
        public string? LastError { get; set; }
        public int InitCount, UpdateCount, RenderCount, ShutdownCount;
        public Action? OnInit, OnUpdate, OnRender, OnShutdown;
        public List<string>? Order;
        public FakeModule(string name, List<string>? order = null) { Name = name; Order = order; }
        public void Initialize() { InitCount++; Order?.Add("init:" + Name); OnInit?.Invoke(); }
        public void Update(double deltaTime) { UpdateCount++; Order?.Add("update:" + Name); OnUpdate?.Invoke(); }
        public void Render() { RenderCount++; Order?.Add("render:" + Name); OnRender?.Invoke(); }
        public void Shutdown() { ShutdownCount++; Order?.Add("shutdown:" + Name); OnShutdown?.Invoke(); }
    }

    private sealed class RecordingLogger : ILogger
    {
        public readonly List<string> Infos = new();
        public readonly List<string> Warns = new();
        public readonly List<string> Errors = new();
        public void Info(string message) => Infos.Add(message);
        public void Warn(string message) => Warns.Add(message);
        public void Error(string message, Exception? ex = null) => Errors.Add(message);
        public void Debug(string message) { }
    }

    [Fact]
    public void ModuleManager_CallsLifecycleInOrder_AndLogsOk()
    {
        var log = new RecordingLogger();
        var order = new List<string>();
        var a = new FakeModule("A", order);
        var b = new FakeModule("B", order);
        var mgr = new ModuleManager(log);
        mgr.Add(a);
        mgr.Add(b);

        mgr.InitializeAll();
        mgr.UpdateAll(0.016);
        mgr.RenderAll();
        mgr.ShutdownAll();

        Assert.Equal(new[] { "init:A", "init:B", "update:A", "update:B", "render:A", "render:B", "shutdown:B", "shutdown:A" }, order);
        Assert.Equal(1, a.InitCount);
        Assert.Equal(1, b.ShutdownCount);
        Assert.Contains("[OK] A initialized", log.Infos);
        Assert.Contains("[OK] A shutdown", log.Infos);
        Assert.Null(mgr.FaultSummary);
        Assert.Empty(mgr.ManagerFaultedModules);
    }

    [Fact]
    public void ModuleManager_InitializeFault_DisablesModuleForSession()
    {
        var log = new RecordingLogger();
        var bad = new FakeModule("Bad") { OnInit = () => throw new InvalidOperationException("init-boom") };
        var good = new FakeModule("Good");
        var mgr = new ModuleManager(log);
        mgr.Add(bad);
        mgr.Add(good);

        mgr.InitializeAll();
        mgr.UpdateAll(0.016);
        mgr.RenderAll();
        mgr.InitializeAll(); // modulo em falha nao e' reinicializado

        Assert.Equal(1, bad.InitCount);
        Assert.Equal(0, bad.UpdateCount);
        Assert.Equal(0, bad.RenderCount);
        Assert.Equal(1, good.UpdateCount);
        Assert.Equal(1, good.RenderCount);
        Assert.Contains(bad, mgr.ManagerFaultedModules);
        Assert.NotNull(mgr.FaultSummary);
        Assert.Contains("Bad", mgr.FaultSummary);
        Assert.Single(log.Errors);
        Assert.Contains("[FAIL] Bad initialize", log.Errors[0]);
    }

    [Fact]
    public void ModuleManager_RuntimeFault_DisablesOnlyFaultingModule()
    {
        var log = new RecordingLogger();
        var bad = new FakeModule("BadUpdate") { OnUpdate = () => throw new Exception("update-boom") };
        var good = new FakeModule("GoodUpdate");
        var mgr = new ModuleManager(log);
        mgr.Add(bad);
        mgr.Add(good);

        mgr.InitializeAll();
        mgr.UpdateAll(0.016);
        mgr.UpdateAll(0.016);

        Assert.Equal(1, bad.UpdateCount); // segunda passada pula o modulo falho
        Assert.Equal(2, good.UpdateCount);
        Assert.Equal(1, mgr.ManagerFaultedModules.Count);
        Assert.Contains("[FAIL] BadUpdate update", log.Errors[0]);
    }

    [Fact]
    public void ModuleManager_SkipsModulesReportingFaultedHealth()
    {
        var log = new RecordingLogger();
        var externallyFaulted = new FakeModule("Degraded") { Health = ModuleHealth.Faulted };
        var ok = new FakeModule("Ok");
        var mgr = new ModuleManager(log);
        mgr.Add(externallyFaulted);
        mgr.Add(ok);

        mgr.InitializeAll();
        mgr.UpdateAll(0.016);
        mgr.RenderAll();

        Assert.Equal(0, externallyFaulted.UpdateCount);
        Assert.Equal(0, externallyFaulted.RenderCount);
        Assert.Equal(1, ok.UpdateCount);
        Assert.Empty(mgr.ManagerFaultedModules); // Health Faulted nao e' falha do manager
        Assert.Null(mgr.FaultSummary);
    }

    [Fact]
    public void ModuleManager_ShutdownFault_DoesNotStopRemainingModules()
    {
        var log = new RecordingLogger();
        var order = new List<string>();
        var a = new FakeModule("A", order);
        var b = new FakeModule("B", order) { OnShutdown = () => throw new Exception("shutdown-boom") };
        var mgr = new ModuleManager(log);
        mgr.Add(a);
        mgr.Add(b);

        mgr.ShutdownAll();

        Assert.Equal(new[] { "shutdown:B", "shutdown:A" }, order);
        Assert.Equal(1, a.ShutdownCount);
        Assert.Contains("[FAIL] B shutdown", log.Errors[0]);
        Assert.Contains(b, mgr.ManagerFaultedModules);
    }

    // ---------- TimerResolution ----------

    private static bool TimerActive()
    {
        var field = typeof(TimerResolution).GetField("_active", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(field);
        return (bool)field!.GetValue(null)!;
    }

    [Fact]
    public void TimerResolution_BeginEnd_IsPairedAndIdempotent()
    {
        // Chame primeiro End para deixar o estado conhecido (false), depois o
        // par idempotente; no finally encerra para nao vazar resolucao 1ms.
        TimerResolution.End();
        Assert.False(TimerActive());
        try
        {
            TimerResolution.Begin();
            Assert.True(TimerActive());
            TimerResolution.Begin(); // segundo Begin nao re-aplica
            Assert.True(TimerActive());
            TimerResolution.End();
            Assert.False(TimerActive());
            TimerResolution.End(); // segundo End nao despareia
            Assert.False(TimerActive());
        }
        finally
        {
            TimerResolution.End();
        }
    }
}
