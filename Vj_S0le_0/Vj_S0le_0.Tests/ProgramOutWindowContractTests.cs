using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Vj_S0le_0.Tests;

/// <summary>
/// Contrato do program-out window. Regressão do bug de 2026-12-28: a
/// "tela cheia" abria a janela dedicada mas ficava PRETA — frames chegavam
/// (cap-prog ~1ms) e mesmo assim nada aparecia. Causa raiz medida com
/// sonda: WriteableBitmap.WritePixels faz VerifyAccess e lança
/// InvalidOperationException fora da thread dona — a thread
/// "ProgramOut-Presenter" falhava em TODO frame e o catch{} engolia o
/// erro. A correção drena o slot pending num DispatcherTimer da UI
/// thread (latest-wins), que é a única autorizada a escrever o bitmap.
/// Este teste congela: nenhum new Thread no arquivo, WritePixels dentro
/// de DrainPendingFrame (UI), e o diagnóstico de falha não pode voltar
/// a ser silencioso.
/// </summary>
public class ProgramOutWindowContractTests
{
    private static string RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.GetFiles(dir.FullName, "Vj_S0le_0.slnx").Length > 0)
                break;
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        return Path.Combine(new[] { dir!.FullName, "Vj_S0le_0" }.Concat(parts).ToArray());
    }

    private static string Src()
        => File.ReadAllText(RepoFile("ProgramOutWindow.xaml.cs"));

    [Fact]
    public void WritePixels_Runs_On_Ui_Thread_Not_Background_Thread()
    {
        var src = Src();
        // Nenhuma thread de background pode escrever o WriteableBitmap:
        // WritePixels faz VerifyAccess e explode cross-thread.
        Assert.DoesNotContain("new Thread(", src);
        Assert.DoesNotContain("PresenterLoop", src);
        Assert.Contains("DispatcherTimer", src);
        Assert.Contains("DrainPendingFrame", src);
    }

    [Fact]
    public void SetFrame_Stays_Light_On_Render_Thread()
    {
        var src = Src();
        // SetFrame (render thread) só pode copiar para o slot pending:
        // WritePixels/WriteableBitmap dentro dele voltaria a pagar o custo
        // na render thread ou falhar por VerifyAccess.
        var setFrame = src.Substring(src.IndexOf("public void SetFrame"),
            src.IndexOf("private void DrainPendingFrame") - src.IndexOf("public void SetFrame"));
        Assert.DoesNotContain("WritePixels(", setFrame);
        Assert.DoesNotContain(".WritePixels", setFrame);
        Assert.DoesNotContain("Dispatcher", setFrame);
    }

    [Fact]
    public void WritePixels_Failure_Is_Not_Silent()
    {
        var src = Src();
        // O catch do dreno precisa reportar via Diagnostics — catch vazio
        // foi o que escondeu a tela preta por uma sessão inteira.
        Assert.Contains("Diagnostics?.Invoke($\"[ProgramOut] WritePixels failed", src);
        Assert.Contains("first frame presented", src);
    }
}
