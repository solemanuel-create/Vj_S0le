using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato do ciclo de vida do bridge Kinect: replug/unplug não pode deixar
/// o app preso em kinect:offline. Regressão do bug real observado em
/// 2026-12-22 — o bridge morria com o sensor e Start() retornava cedo porque
/// _process nunca era limpo fora de Stop(), então o retry do KinectModule
/// nunca respawnava. O processo zumbi (vivo, sem saída) tinha o mesmo
/// efeito via Ready velho-true.
/// </summary>
public class KinectBridgeLifecycleContractTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
            dir = dir.Parent;
        return dir?.FullName
            ?? throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);
    }

    private static string ReadKinectSource(string file)
        => File.ReadAllText(Path.Combine(RepoRoot(), "Vj_S0le_0", "Kinect", file));

    [Fact]
    public void StartRespawnsDeadOrStaleBridgeInsteadOfEarlyReturn()
    {
        var cs = ReadKinectSource("KinectSensorAccess.cs");
        var start = cs.IndexOf("public string? Start()", StringComparison.Ordinal);
        Assert.True(start >= 0, "KinectSensorAccess.Start() not found");

        // O early-return só pode valer para processo VIVO e não-estagnado.
        Assert.Contains("HasExited: false } && !wasStale) return null", cs);
        Assert.Contains("IsStale", cs);
        Assert.Contains("_process.Kill(entireProcessTree: true)", cs);
    }

    [Fact]
    public void SpawnResetsReadyTimestampAndJointsSnapshot()
    {
        var cs = ReadKinectSource("KinectSensorAccess.cs");
        var spawn = cs.IndexOf("_process = Process.Start(psi)", StringComparison.Ordinal);
        Assert.True(spawn >= 0, "Process.Start not found");
        var tail = cs.Substring(spawn, Math.Min(1400, cs.Length - spawn));

        // Sem reset, o 1º Start() após respawn veria IsStale=true (timestamp
        // velho) e mataria o bridge recém-nascido; joints velhos alimentariam
        // o tracking até a primeira linha nova.
        Assert.Contains("Ready = false", tail);
        Assert.Contains("_lastLineAt = DateTimeOffset.MinValue", tail);
        Assert.Contains("_jointsSnapshot = Array.Empty<Joint>()", tail);
    }

    [Fact]
    public void StopClearsJointsSoSuspendedSkeletonGoesNeutral()
    {
        var cs = ReadKinectSource("KinectSensorAccess.cs");
        var stop = cs.IndexOf("public void Stop()", StringComparison.Ordinal);
        Assert.True(stop >= 0, "KinectSensorAccess.Stop() not found");
        var tail = cs.Substring(stop, Math.Min(900, cs.Length - stop));

        // Suspend (stream visual kinect:* ou câmera no USB) não pode deixar a
        // última pose congelada alimentando u_tracking_*.
        Assert.Contains("_jointsSnapshot = Array.Empty<Joint>()", tail);
        Assert.Contains("_trackedFrame = 0", tail);
    }

    [Fact]
    public void ModuleUpdateTreatsStaleReadyAsDownSoRetryRuns()
    {
        var cs = ReadKinectSource("KinectModule.cs");

        // Ready velho-true (zumbi) não pode pular o TryStart — era o caminho
        // que deixava o app offline para sempre após replug.
        Assert.Contains("_access.Ready && !_access.IsStale", cs);
    }

    [Fact]
    public void StaleThresholdIsGenerousVsHeartbeat()
    {
        var cs = ReadKinectSource("KinectSensorAccess.cs");

        // Heartbeat do bridge sai a cada ~3s; o limiar precisa ser bem maior
        // para não matar bridge saudável em frame lento.
        var match = System.Text.RegularExpressions.Regex.Match(cs, @"SecondsSinceLine > (\d+)");
        Assert.True(match.Success, "IsStale threshold not found");
        Assert.True(int.Parse(match.Groups[1].Value) >= 8,
            "stale threshold must be >=8s (heartbeat is ~3s)");
    }
}
