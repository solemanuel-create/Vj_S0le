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
/// InvalidOperationException fora da thread dona — primeiro na thread
/// "ProgramOut-Presenter" (tela preta), depois corrigido para a UI thread
/// mas a custo de ~10-15ms/frame 1080p que derrubava o app em cena
/// pesada. Solução final: present via GDI (DIB bottom-up + BitBlt) numa
/// thread dedicada "ProgramOut-Gdi" — zero custo WPF imaging, zero flip.
/// Este teste congela: nada de WriteableBitmap/WritePixels no arquivo,
/// SetFrame leve na render thread, e diagnóstico de falha não-silencioso.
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
    public void Present_Uses_Gdi_Not_Wpf_Imaging()
    {
        var src = Src();
        // WPF imaging está banido do present: WriteableBitmap é
        // VerifyAccess-bound e WritePixels na UI thread custava o show.
        Assert.DoesNotContain("WriteableBitmap(", src);
        Assert.DoesNotContain("WritePixels(", src);
        Assert.DoesNotContain("DispatcherTimer", src);
        // O caminho GDI dedicado é o contrato.
        Assert.Contains("BitBlt", src);
        Assert.Contains("CreateDIBSection", src);
        Assert.Contains("ProgramOut-Gdi", src);
    }

    [Fact]
    public void SetFrame_Stays_Light_On_Render_Thread()
    {
        var src = Src();
        // SetFrame (render thread) só pode copiar para o slot pending:
        // GDI/DIB/BitBlt dentro dele voltaria a pagar o custo na render
        // thread ou falhar por thread-affinity do HWND.
        var setFrame = src.Substring(src.IndexOf("public void SetFrame"),
            src.IndexOf("private void PresenterLoop") - src.IndexOf("public void SetFrame"));
        Assert.DoesNotContain("BitBlt(", setFrame);
        Assert.DoesNotContain("GetDC(", setFrame);
        Assert.DoesNotContain("Marshal.Copy(", setFrame);
    }

    [Fact]
    public void Present_Failure_Is_Not_Silent()
    {
        var src = Src();
        // O catch do apresentador precisa reportar via Diagnostics —
        // catch vazio foi o que escondeu a tela preta por uma sessão.
        Assert.Contains("Diagnostics?.Invoke($\"[ProgramOut] GDI present failed", src);
        Assert.Contains("first frame presented", src);
        Assert.Contains("first SetFrame", src);
    }
}
