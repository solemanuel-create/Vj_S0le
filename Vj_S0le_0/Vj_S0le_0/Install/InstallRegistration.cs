using System;
using Microsoft.Win32;

namespace Vj_S0le_0.Install;

/// <summary>
/// Registro do modo instalacao no startup do Windows (HKCU Run — sem
/// admin). `--install-register` grava `"Vj_S0le_0 Install"` apontando para
/// o proprio exe com `--install --no-dialog`; `--install-unregister`
/// remove. HKCU evita UAC e segue o usuario da sessao de performance.
/// </summary>
public static class InstallRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Vj_S0le_0 Install";

    public static void Register(string exePath, string extraArgs = "")
    {
        var args = "--install --no-dialog" + (extraArgs.Length > 0 ? " " + extraArgs : "");
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKey);
        key.SetValue(ValueName, $"\"{exePath}\" {args}");
    }

    public static void Unregister()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    public static bool IsRegistered()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) != null;
    }
}
