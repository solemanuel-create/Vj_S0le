using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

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
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var msg = $"Erro nao tratado na UI:\n{e.Exception}";
        Console.Error.WriteLine(msg);
        if (!StartupArgs.Contains("--no-dialog", StringComparer.OrdinalIgnoreCase))
            System.Windows.MessageBox.Show(msg, "Vj_S0le_0", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        e.Handled = true;
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            Console.Error.WriteLine($"[FATAL] {ex}");
    }
}
