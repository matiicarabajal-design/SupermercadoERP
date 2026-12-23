using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SupermercadoERP.Desktop.Services;

namespace SupermercadoERP.Desktop.ViewModels;

public partial class DevolucionItemEditViewModel : ObservableObject
{
    public long ProductoId { get; init; }
    public string Descripcion { get; init; } = string.Empty;
    public decimal CantidadVendida { get; init; }
    public decimal CantidadYaDevuelta { get; init; }
    public decimal CantidadDisponible => Math.Max(0m, CantidadVendida - CantidadYaDevuelta);
    public decimal PrecioUnitarioEfectivo { get; init; }
    public Action? OnChanged { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CantidadADevolver))]
    [NotifyPropertyChangedFor(nameof(SubtotalEstimado))]
    private string _cantidadTexto = "0";

    public decimal CantidadADevolver
    {
        get
        {
            if (string.IsNullOrWhiteSpace(CantidadTexto)) return 0m;
            return decimal.TryParse(
                CantidadTexto.Replace(',', '.'),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out var v) && v > 0m ? v : 0m;
        }
    }

    public decimal SubtotalEstimado =>
        Math.Round(Math.Min(CantidadADevolver, CantidadDisponible) * PrecioUnitarioEfectivo, 2, MidpointRounding.AwayFromZero);

    public bool Validar(out decimal cantidad)
    {
        if (string.IsNullOrWhiteSpace(CantidadTexto))
        {
            cantidad = 0m;
            return true;
        }

        if (!decimal.TryParse(
                CantidadTexto.Replace(',', '.'),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out var v) || v < 0m)
        {
            cantidad = 0m;
            return false;
        }

        cantidad = v;
        return v <= CantidadDisponible;
    }

    partial void OnCantidadTextoChanged(string value) => OnChanged?.Invoke();
}

public partial class MainWindowViewModel
{
    public ObservableCollection<DevolucionItemEditViewModel> ItemsParaDevolver { get; } = new();
    public ObservableCollection<DevolucionResumenDto> DevolucionesDeVenta { get; } = new();

    [ObservableProperty]
    private string _motivoAnulacionTexto = string.Empty;

    [ObservableProperty]
    private string _motivoDevolucionTexto = string.Empty;

    [ObservableProperty]
    private MedioPagoOpcion? _medioPagoDevolucionSeleccionado;

    [ObservableProperty]
    private decimal _totalEstimadoDevolucion;

    public bool PuedeOperarSobreVentaSeleccionada =>
        EsAdmin && VentaSeleccionadaDetalle is not null && VentaSeleccionadaDetalle.Estado == "COMPLETADA";

    public bool VentaSeleccionadaEstaAnulada =>
        VentaSeleccionadaDetalle is not null && VentaSeleccionadaDetalle.Estado == "ANULADA";

    public bool HayItemsDevolvibles => ItemsParaDevolver.Count > 0;
    public bool HayDevolucionesRegistradas => DevolucionesDeVenta.Count > 0;

    private async Task CargarDevolucionesDeVentaAsync(VentaDetalleDto? detalle)
    {
        ItemsParaDevolver.Clear();
        DevolucionesDeVenta.Clear();
        TotalEstimadoDevolucion = 0m;
        MotivoDevolucionTexto = string.Empty;
        MedioPagoDevolucionSeleccionado ??= MediosPago.FirstOrDefault();

        OnPropertyChanged(nameof(PuedeOperarSobreVentaSeleccionada));
        OnPropertyChanged(nameof(VentaSeleccionadaEstaAnulada));

        if (detalle is null)
        {
            OnPropertyChanged(nameof(HayItemsDevolvibles));
            OnPropertyChanged(nameof(HayDevolucionesRegistradas));
            return;
        }

        var factorNeto = detalle.Subtotal > 0m ? (detalle.Total / detalle.Subtotal) : 1m;
        foreach (var it in detalle.Items)
        {
            var disp = it.Cantidad - it.CantidadDevuelta;
            if (disp <= 0m) continue;

            var precioEfectivo = it.Cantidad > 0m ? (it.Subtotal / it.Cantidad) * factorNeto : 0m;
            var vmItem = new DevolucionItemEditViewModel
            {
                ProductoId = it.ProductoId,
                Descripcion = it.Descripcion,
                CantidadVendida = it.Cantidad,
                CantidadYaDevuelta = it.CantidadDevuelta,
                PrecioUnitarioEfectivo = Math.Round(precioEfectivo, 2, MidpointRounding.AwayFromZero),
                OnChanged = RecalcularTotalDevolucion
            };
            ItemsParaDevolver.Add(vmItem);
        }

        var historial = await _api.ObtenerDevolucionesVentaAsync(detalle.Id);
        foreach (var d in historial)
            DevolucionesDeVenta.Add(d);

        OnPropertyChanged(nameof(HayItemsDevolvibles));
        OnPropertyChanged(nameof(HayDevolucionesRegistradas));
    }

    private void RecalcularTotalDevolucion()
    {
        TotalEstimadoDevolucion = ItemsParaDevolver.Sum(i => i.SubtotalEstimado);
    }

    [RelayCommand]
    private async Task ConfirmarAnularVentaSeleccionadaAsync()
    {
        if (VentaSeleccionadaDetalle is null) return;
        MensajeVentas = string.Empty;

        var motivo = MotivoAnulacionTexto.Trim();
        if (string.IsNullOrWhiteSpace(motivo))
        {
            MensajeVentas = "Ingresá el motivo de anulación antes de confirmar.";
            return;
        }

        var ventaId = VentaSeleccionadaDetalle.Id;
        var (ok, error) = await _api.AnularVentaAsync(ventaId, motivo);
        if (!ok)
        {
            MensajeVentas = $"No se pudo anular venta #{ventaId}: {error}";
            return;
        }

        MotivoAnulacionTexto = string.Empty;
        await CargarVentasRecientesAsync();
        VentaSeleccionadaDetalle = await _api.ObtenerVentaPorIdAsync(ventaId);
        await CargarDevolucionesDeVentaAsync(VentaSeleccionadaDetalle);
        MensajeVentas = $"Venta #{ventaId} anulada y stock reingresado.";
    }

    [RelayCommand]
    private async Task RegistrarDevolucionParcialAsync()
    {
        if (VentaSeleccionadaDetalle is null) return;
        MensajeVentas = string.Empty;

        if (VentaSeleccionadaDetalle.Estado != "COMPLETADA")
        {
            MensajeVentas = "Solo podés registrar devoluciones sobre ventas completadas.";
            return;
        }

        var motivo = MotivoDevolucionTexto.Trim();
        if (string.IsNullOrWhiteSpace(motivo))
        {
            MensajeVentas = "Ingresá el motivo de la devolución.";
            return;
        }

        var itemsReq = new System.Collections.Generic.List<RegistrarDevolucionItemRequest>();
        foreach (var row in ItemsParaDevolver)
        {
            if (!row.Validar(out var cant))
            {
                MensajeVentas = $"Cantidad inválida para '{row.Descripcion}' (máx. disponible: {row.CantidadDisponible:0.###}).";
                return;
            }
            if (cant > 0m)
                itemsReq.Add(new RegistrarDevolucionItemRequest(row.ProductoId, cant));
        }

        if (itemsReq.Count == 0)
        {
            MensajeVentas = "Indicá una cantidad mayor a 0 en al menos un producto.";
            return;
        }

        var medioId = (MedioPagoDevolucionSeleccionado ?? MediosPago[0]).Id;
        long? cajaId = (HayCajaAbierta && !CajaPerteneceAOtroUsuario && CajaActual is not null)
            ? CajaActual.Id
            : null;

        var req = new RegistrarDevolucionRequest(
            CajaId: cajaId,
            MedioPagoId: medioId,
            Motivo: motivo,
            Items: itemsReq
        );

        var ventaId = VentaSeleccionadaDetalle.Id;
        var (ok, data, error) = await _api.RegistrarDevolucionAsync(ventaId, req);
        if (!ok || data is null)
        {
            MensajeVentas = $"No se pudo registrar la devolución: {error}";
            return;
        }

        await CargarVentasRecientesAsync();
        VentaSeleccionadaDetalle = await _api.ObtenerVentaPorIdAsync(ventaId);
        await CargarDevolucionesDeVentaAsync(VentaSeleccionadaDetalle);
        MensajeVentas = $"Devolución #{data.Id} registrada: ${data.TotalReintegrado:N2} reintegrados y stock actualizado.";
    }
}
