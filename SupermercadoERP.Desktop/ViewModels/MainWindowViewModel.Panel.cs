using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SupermercadoERP.Desktop.ViewModels;

public partial class MainWindowViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AnchoPanelIzquierdo))]
    [NotifyPropertyChangedFor(nameof(MostrarTextoPanelIzquierdo))]
    [NotifyPropertyChangedFor(nameof(IconoTogglePanel))]
    [NotifyPropertyChangedFor(nameof(TooltipTogglePanel))]
    private bool _panelIzquierdoColapsado;

    public double AnchoPanelIzquierdo => PanelIzquierdoColapsado ? 64 : 215;
    public bool MostrarTextoPanelIzquierdo => !PanelIzquierdoColapsado;
    public string IconoTogglePanel => PanelIzquierdoColapsado ? "»" : "«";
    public string TooltipTogglePanel => PanelIzquierdoColapsado ? "Expandir menú (Ctrl+B)" : "Contraer menú (Ctrl+B)";

    [RelayCommand]
    private void AlternarPanelIzquierdo()
    {
        PanelIzquierdoColapsado = !PanelIzquierdoColapsado;
    }
}
