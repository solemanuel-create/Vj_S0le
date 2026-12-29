using System.Windows;

namespace Vj_S0le_0;

public partial class MainWindow
{
    private void ControlPanelTab_Click(object sender, RoutedEventArgs e)
    {
        var timeline = ReferenceEquals(sender, TimelineControlsTab);
        GlobalEffectsPane.Visibility = timeline ? Visibility.Collapsed : Visibility.Visible;
        TimelinePane.Visibility = timeline ? Visibility.Visible : Visibility.Collapsed;
        EffectsControlsTab.Style = (Style)FindResource(timeline ? "SegBtn" : "SegBtnOn");
        TimelineControlsTab.Style = (Style)FindResource(timeline ? "SegBtnOn" : "SegBtn");
        // O timer só repinta o pane visível; ao alternar, sincroniza na hora.
        if (timeline) RefreshCinemaPanel();
        else RefreshGenerativePanel();
    }
}
