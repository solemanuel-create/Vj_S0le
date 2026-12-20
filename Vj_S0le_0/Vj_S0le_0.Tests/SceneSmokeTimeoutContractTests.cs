using System;
using System.IO;
using System.Reflection;
using Vj_S0le_0;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// O smoke de cenas roda em STA/OpenGL, indisponível no host de testes. Estes
/// testes exercitam o cálculo puro do deadline e fixam no código-fonte que os
/// dois estágios (reset e switch) usam a duração configurada da transição em
/// vez do timeout fixo de 2 s que abortava antes do probe de crossfade.
/// </summary>
public class SceneSmokeTimeoutContractTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Vj_S0le_0.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Vj_S0le_0.slnx not found above " + AppContext.BaseDirectory);
    }

    private static string MethodBody(string source, string signature)
    {
        var start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"método '{signature}' não encontrado");
        var open = source.IndexOf('{', start);
        Assert.True(open >= 0, $"chave de abertura de '{signature}' não encontrada");
        var depth = 0;
        for (var i = open; i < source.Length; i++)
        {
            if (source[i] == '{') depth++;
            else if (source[i] == '}')
            {
                depth--;
                if (depth == 0) return source.Substring(start, i - start + 1);
            }
        }
        throw new InvalidOperationException($"chaves desbalanceadas em '{signature}'");
    }

    [Fact]
    public void SceneSmokeTimeoutFollowsConfiguredTransitionWithMargin()
    {
        var method = typeof(MainWindow).GetMethod("SceneSmokeTimeoutMs", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);

        var cases = new (int TransitionMs, int ExpectedMs)[]
        {
            (-1, 2000),
            (0, 2000),
            (500, 2000),
            (1500, 2500),
            (5000, 6000),
            (int.MaxValue, int.MaxValue)
        };
        foreach (var (transitionMs, expectedMs) in cases)
            Assert.Equal(expectedMs, (int)method!.Invoke(null, new object[] { transitionMs })!);
    }

    [Fact]
    public void ResetAndSwitchDeadlinesUseConfiguredTransition()
    {
        var root = RepoRoot();
        var source = File.ReadAllText(Path.Combine(root, "Vj_S0le_0", "MainWindow.Smokes.cs"));

        var reset = MethodBody(source, "private void RunSceneSmoke()");
        var startSwitch = MethodBody(source, "private void StartSceneSwitchSmoke()");

        // Outros smokes (MIDI/shader/generativo) seguem com o próprio deadline fixo.
        Assert.DoesNotContain("AddSeconds(2)", reset);
        Assert.DoesNotContain("AddSeconds(2)", startSwitch);
        Assert.Contains("AddMilliseconds(SceneSmokeTimeoutMs(_scenes.TransitionMs))", reset);
        Assert.Contains("AddMilliseconds(SceneSmokeTimeoutMs(_scenes?.TransitionMs ?? 0))", startSwitch);
    }
}
