using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Vj_S0le_0.Install;

namespace Vj_S0le_0;

public partial class App : System.Windows.Application
{
    public static string[] StartupArgs { get; private set; } = Array.Empty<string>();

    protected override void OnStartup(StartupEventArgs e)
    {
        StartupArgs = e.Args ?? Array.Empty<string>();
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

        // Modos headless (Fase 15): rodam antes da MainWindow existir e
        // nunca a abrem — Shutdown() aqui impede o StartupUri.
        var args = StartupArgs;
        if (args.Contains("--watchdog", StringComparer.OrdinalIgnoreCase))
        {
            var code = WatchdogRunner.Run(args);
            Shutdown(code);
            return;
        }
        if (args.Contains("--install-register", StringComparer.OrdinalIgnoreCase))
        {
            var extra = string.Join(' ', args.SkipWhile(a => !a.Equals("--install-register", StringComparison.OrdinalIgnoreCase)).Skip(1));
            InstallRegistration.Register(Environment.ProcessPath ?? "", extra);
            Shutdown(0);
            return;
        }
        if (args.Contains("--install-unregister", StringComparer.OrdinalIgnoreCase))
        {
            InstallRegistration.Unregister();
            Shutdown(0);
            return;
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var msg = $"Erro nao tratado na UI:\n{e.Exception}";
        Console.Error.WriteLine(msg);
        if (!StartupArgs.Contains("--no-dialog", StringComparer.OrdinalIgnoreCase)
            && !StartupArgs.Contains("--install", StringComparer.OrdinalIgnoreCase))
            System.Windows.MessageBox.Show(msg, "Vj_S0le_0", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        e.Handled = true;
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            Console.Error.WriteLine($"[FATAL] {ex}");
    }
}
