using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SupermercadoERP.Desktop.Services;

namespace SupermercadoERP.Desktop.ViewModels;

public partial class MainWindowViewModel
{
    [RelayCommand]
    private async Task AbrirCajonDineroAsync()
    {
        var (ok, msg) = await EscPosPrinterService.AbrirCajonAsync(_terminal);
        EsError = !ok;
        MensajeEstado = ok ? $"Cajón: {msg}" : msg;
    }

    [RelayCommand]
    private async Task ImprimirTicketTermicoSeleccionadoAsync()
    {
        if (VentaSeleccionadaDetalle is null)
        {
            MensajeVentas = "Seleccioná una venta para imprimir en impresora térmica.";
            return;
        }

        var texto = TicketService.ConstruirTextoTermico(
            VentaSeleccionadaDetalle,
            _terminal.AnchoTicketChars,
            _terminal.Nombre);

        var (ok, msg) = await EscPosPrinterService.ImprimirTicketAsync(
            _terminal, texto, abrirCajon: false);

        MensajeVentas = ok ? $"Ticket ESC/POS: {msg}" : msg;
    }
}
