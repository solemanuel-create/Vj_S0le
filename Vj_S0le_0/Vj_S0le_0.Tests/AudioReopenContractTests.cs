using System;
using System.IO;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato do retry de reabertura do AudioModule. Regressão do caso real
/// de 2026-12-23: após reboot do laptop o app abriu antes do Studio 24c
/// terminar de enumerar no waveIn — "No input device" uma vez e o módulo
/// ficava "unavailable" para sempre (rms=0,000, shaders mudos), mesmo com o
/// dispositivo presente segundos depois. Mesmo padrão do KinectModule
/// (TryStart a cada ~5s): o áudio deve tentar reabrir enquanto enabled e
/// sem device, e o warn não pode spammar a cada tentativa.
/// </summary>
public class AudioReopenContractTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
            dir = dir.Parent;
        return dir?.FullName
            ?? throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);
    }

    private static string ReadAudioModule()
        => File.ReadAllText(Path.Combine(RepoRoot(), "Vj_S0le_0", "Audio", "AudioModule.cs"));

    [Fact]
    public void Update_Retries_OpenDevice_While_Enabled_And_No_Device()
    {
        var cs = ReadAudioModule();
        var update = cs.IndexOf("public void Update(double deltaTime)", StringComparison.Ordinal);
        Assert.True(update >= 0, "AudioModule.Update not found");
        var tail = cs.Substring(update, Math.Min(2500, cs.Length - update));

        // O retry precisa existir no Update (não só em SetInputDevice) —
        // é o único caminho que roda sozinho quando o device "aparece".
        Assert.Contains("_reopenMs >= 5000", tail);
        Assert.Contains("OpenDevice();", tail);
        Assert.Contains("!DeviceOpen", tail);
        Assert.Contains("!_smokeSource", tail);
    }

    [Fact]
    public void NoDevice_Warn_Is_Throttled_For_Retry()
    {
        var cs = ReadAudioModule();
        // Sem throttle, o retry de 5s logaria o warn ~12x/min para sempre.
        Assert.Contains("_lastNoDeviceWarnMs", cs);
        Assert.Contains("_clockMs - _lastNoDeviceWarnMs >= 30000", cs);
    }

    [Fact]
    public void Retry_Does_Not_Fire_When_Smoke_Or_Disabled()
    {
        var cs = ReadAudioModule();
        var update = cs.IndexOf("public void Update(double deltaTime)", StringComparison.Ordinal);
        var tail = cs.Substring(update, Math.Min(2500, cs.Length - update));
        // Settings.Enabled && !DeviceOpen && !_smokeSource — smoke injetado
        // e módulo desligado não podem disparar abertura de hardware real.
        Assert.Contains("Settings.Enabled && !DeviceOpen && !_smokeSource", tail);
    }
}
