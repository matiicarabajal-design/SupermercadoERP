using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SupermercadoERP.Desktop.Services;

namespace SupermercadoERP.Desktop.ViewModels;

public partial class MainWindowViewModel
{
    [ObservableProperty] private bool _mostrarPanelFiscal;
    [ObservableProperty] private string _fiscalRazonSocial = string.Empty;
    [ObservableProperty] private string _fiscalCuit = string.Empty;
    [ObservableProperty] private string _fiscalCondicionIva = "RESPONSABLE_INSCRIPTO";
    [ObservableProperty] private string _fiscalPuntoVentaTexto = "1";
    [ObservableProperty] private string _fiscalIngresosBrutos = string.Empty;
    [ObservableProperty] private string _fiscalDomicilio = string.Empty;
    [ObservableProperty] private string _fiscalModoAfip = "SIMULADO";
    [ObservableProperty] private string _fiscalCertificadoPfxPath = string.Empty;
    [ObservableProperty] private string _fiscalCertificadoPassword = string.Empty;
    [ObservableProperty] private string _mensajeFiscal = string.Empty;

    public ObservableCollection<string> CondicionesIvaEmisor { get; } =
        new() { "RESPONSABLE_INSCRIPTO", "MONOTRIBUTO", "EXENTO" };

    public ObservableCollection<string> ModosAfip { get; } =
        new() { "SIMULADO", "HOMOLOGACION", "PRODUCCION" };

    public ObservableCollection<ComprobanteFiscalDto> ComprobantesFiscales { get; } = new();

    [RelayCommand]
    private async Task AbrirPanelFiscalAsync()
    {
        MensajeFiscal = string.Empty;
        MostrarPanelFiscal = true;
        await CargarDatosFiscalesAsync();
    }

    [RelayCommand]
    private void CerrarPanelFiscal() => MostrarPanelFiscal = false;

    [RelayCommand]
    private async Task CargarDatosFiscalesAsync()
    {
        var cfg = await _api.GetConfigFiscalAsync();
        if (cfg is not null)
        {
            FiscalRazonSocial = cfg.RazonSocial;
            FiscalCuit = cfg.Cuit;
            FiscalCondicionIva = cfg.CondicionIva;
            FiscalPuntoVentaTexto = cfg.PuntoVenta.ToString();
            FiscalIngresosBrutos = cfg.IngresosBrutos ?? string.Empty;
            FiscalDomicilio = cfg.DomicilioComercial ?? string.Empty;
            FiscalModoAfip = cfg.ModoAfip;
            FiscalCertificadoPfxPath = cfg.CertificadoPfxPath ?? string.Empty;
            FiscalCertificadoPassword = string.Empty;
        }

        var comps = await _api.ListarComprobantesFiscalesAsync(50);
        ComprobantesFiscales.Clear();
        foreach (var c in comps) ComprobantesFiscales.Add(c);
    }

    [RelayCommand]
    private async Task GuardarConfigFiscalAsync()
    {
        if (!int.TryParse(FiscalPuntoVentaTexto, out var pv) || pv <= 0)
        {
            MensajeFiscal = "El punto de venta debe ser un número entero mayor a 0.";
            return;
        }

        var payload = new
        {
            razonSocial = FiscalRazonSocial.Trim(),
            cuit = FiscalCuit.Trim(),
            condicionIva = FiscalCondicionIva,
            puntoVenta = pv,
            ingresosBrutos = string.IsNullOrWhiteSpace(FiscalIngresosBrutos) ? null : FiscalIngresosBrutos.Trim(),
            inicioActividades = (string?)null,
            domicilioComercial = string.IsNullOrWhiteSpace(FiscalDomicilio) ? null : FiscalDomicilio.Trim(),
            modoAfip = FiscalModoAfip,
            certificadoPfxPath = string.IsNullOrWhiteSpace(FiscalCertificadoPfxPath) ? null : FiscalCertificadoPfxPath.Trim(),
            certificadoPassword = string.IsNullOrWhiteSpace(FiscalCertificadoPassword) ? null : FiscalCertificadoPassword
        };

        var (ok, msg) = await _api.GuardarConfigFiscalAsync(payload);
        MensajeFiscal = msg;
        if (ok) FiscalCertificadoPassword = string.Empty;
    }

    [RelayCommand]
    private async Task EmitirFacturaVentaSeleccionadaAsync()
    {
        if (VentaSeleccionadaDetalle is null)
        {
            MensajeVentas = "Seleccioná una venta primero.";
            return;
        }

        var (ok, data, msg) = await _api.EmitirFacturaVentaAsync(VentaSeleccionadaDetalle.Id);
        if (ok && data is not null)
        {
            MensajeVentas = $"Factura {data.Letra} {data.PuntoVenta:D4}-{data.NumeroComprobante:D8} emitida ({data.Modo}) · CAE: {data.Cae} (Vto: {data.CaeVencimiento})";
        }
        else
        {
            MensajeVentas = $"Error al facturar: {msg}";
        }
    }
}
