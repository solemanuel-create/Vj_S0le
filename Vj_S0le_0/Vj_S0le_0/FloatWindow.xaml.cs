using System.Windows;
using System.Windows.Controls;

namespace Vj_S0le_0;

/// <summary>
/// Shell da janela de painel flutuante (I6): tamanho minimo, cores, fonte e
/// ScrollViewer vivem em FloatWindow.xaml; o MainWindow.Float.cs apenas
/// reparenta os paineis do inspector para <see cref="Host"/>.
/// </summary>
public partial class FloatWindow : Window
{
    public FloatWindow(string title)
    {
        InitializeComponent();
        Title = title;
    }

    /// <summary>Container dos paineis reparentados (StackPanel do XAML).</summary>
    public StackPanel Host => PanelHost;
}
