using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SupermercadoERP.Desktop.Services;

namespace SupermercadoERP.Desktop.ViewModels;

public record RedondeoOpcion(decimal Valor, string Etiqueta);

public partial class MainWindowViewModel
{
    // --- Descuento general ($ o %) ---
    public ObservableCollection<string> TiposDescuento { get; } = new() { "$", "%" };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarDescuentoPorcentaje))]
    private string _tipoDescuentoSeleccionado = "$";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarDescuentoPorcentaje))]
    private decimal _descuentoAplicadoMonto;

    public bool MostrarDescuentoPorcentaje =>
        TipoDescuentoSeleccionado == "%" && DescuentoAplicadoMonto > 0m;

    partial void OnTipoDescuentoSeleccionadoChanged(string value)
    {
        RecalcularTotal();
    }

    // --- Actualización masiva de precios ---
    public ObservableCollection<string> AlcancesAjustePrecios { get; } = new()
    {
        "TODOS",
        "CATEGORIA",
        "PROVEEDOR"
    };

    public ObservableCollection<RedondeoOpcion> OpcionesRedondeo { get; } = new()
    {
        new(0m, "Sin redondeo (exacto)"),
        new(1m, "Al peso ($1)"),
        new(10m, "A $10"),
        new(50m, "A $50"),
        new(100m, "A $100")
    };

    public ObservableCollection<ProveedorDto> ProveedoresAjuste { get; } = new();
    public ObservableCollection<PreviewAjusteProductoDto> PreviewAjusteProductos { get; } = new();
    public ObservableCollection<HistorialAjustePreciosDto> HistorialAjustesPrecios { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarFiltroTodosAjuste))]
    [NotifyPropertyChangedFor(nameof(MostrarFiltroCategoriaAjuste))]
    [NotifyPropertyChangedFor(nameof(MostrarFiltroProveedorAjuste))]
    private string _alcanceAjusteSeleccionado = "TODOS";

    public bool MostrarFiltroTodosAjuste => AlcanceAjusteSeleccionado == "TODOS";
    public bool MostrarFiltroCategoriaAjuste => AlcanceAjusteSeleccionado == "CATEGORIA";
    public bool MostrarFiltroProveedorAjuste => AlcanceAjusteSeleccionado == "PROVEEDOR";

    [ObservableProperty]
    private CategoriaDto? _categoriaAjusteSeleccionada;

    [ObservableProperty]
    private ProveedorDto? _proveedorAjusteSeleccionado;

    [ObservableProperty]
    private string _porcentajeAjusteTexto = "10";

    [ObservableProperty]
    private RedondeoOpcion? _redondeoAjusteSeleccionado;

    [ObservableProperty]
    private string _motivoAjusteTexto = string.Empty;

    [ObservableProperty]
    private string _mensajeAjustePrecios = string.Empty;

    [ObservableProperty]
    private string _resumenPreviewAjuste = "Presioná \"Vista previa\" para revisar los precios antes de aplicar.";

    private async Task CargarDatosAjustePreciosAsync()
    {
        RedondeoAjusteSeleccionado ??= OpcionesRedondeo[0];

        var provs = await _api.ObtenerProveedoresAsync();
        ProveedoresAjuste.Clear();
        foreach (var p in provs)
            ProveedoresAjuste.Add(p);

        CategoriaAjusteSeleccionada ??= Categorias.FirstOrDefault();
        ProveedorAjusteSeleccionado ??= ProveedoresAjuste.FirstOrDefault();

        await CargarHistorialAjustesPreciosAsync();
    }

    [RelayCommand]
    private async Task CargarHistorialAjustesPreciosAsync()
    {
        var hist = await _api.ObtenerHistorialAjustesPreciosAsync(50);
        HistorialAjustesPrecios.Clear();
        foreach (var h in hist)
            HistorialAjustesPrecios.Add(h);
    }

    private (bool Ok, AjustePreciosRequest? Request, string? Error) ConstruirRequestAjustePrecios()
    {
        if (!TryParseDecimal(PorcentajeAjusteTexto, out var porcentaje) ||
            porcentaje == 0m || porcentaje <= -100m || porcentaje > 1000m)
        {
            return (false, null, "Ingresá un porcentaje válido (distinto de 0, mayor a -100 y hasta 1000).");
        }

        long? catId = null;
        long? provId = null;

        if (AlcanceAjusteSeleccionado == "CATEGORIA")
        {
            if (CategoriaAjusteSeleccionada is null)
                return (false, null, "Seleccioná una categoría.");
            catId = CategoriaAjusteSeleccionada.Id;
        }
        else if (AlcanceAjusteSeleccionado == "PROVEEDOR")
        {
            if (ProveedorAjusteSeleccionado is null)
                return (false, null, "Seleccioná un proveedor con compras registradas.");
            provId = ProveedorAjusteSeleccionado.Id;
        }

        var redondeo = RedondeoAjusteSeleccionado?.Valor ?? 0m;
        var motivo = string.IsNullOrWhiteSpace(MotivoAjusteTexto) ? null : MotivoAjusteTexto.Trim();

        return (true, new AjustePreciosRequest(
            Alcance: AlcanceAjusteSeleccionado,
            CategoriaId: catId,
            ProveedorId: provId,
            Porcentaje: porcentaje,
            Redondeo: redondeo,
            Motivo: motivo), null);
    }

    [RelayCommand]
    private async Task PrevisualizarAjustePreciosAsync()
    {
        MensajeAjustePrecios = string.Empty;
        var (okReq, req, errReq) = ConstruirRequestAjustePrecios();
        if (!okReq || req is null)
        {
            MensajeAjustePrecios = errReq ?? "Datos inválidos.";
            return;
        }

        var (ok, data, error) = await _api.PreviewAjustePreciosAsync(req);
        if (!ok || data is null)
        {
            MensajeAjustePrecios = $"Error al generar vista previa: {error}";
            return;
        }

        PreviewAjusteProductos.Clear();
        foreach (var item in data)
            PreviewAjusteProductos.Add(item);

        ResumenPreviewAjuste = data.Count == 0
            ? "No se encontraron productos activos para ese filtro."
            : $"{data.Count} producto(s) afectado(s) con {req.Porcentaje:+0.##;-0.##;0}% (redondeo: ${req.Redondeo:0.##}).";
    }

    [RelayCommand]
    private async Task AplicarAjustePreciosAsync()
    {
        MensajeAjustePrecios = string.Empty;
        var (okReq, req, errReq) = ConstruirRequestAjustePrecios();
        if (!okReq || req is null)
        {
            MensajeAjustePrecios = errReq ?? "Datos inválidos.";
            return;
        }

        var (ok, data, error) = await _api.AplicarAjustePreciosAsync(req);
        if (!ok || data is null)
        {
            MensajeAjustePrecios = $"Error al aplicar ajuste: {error}";
            return;
        }

        PreviewAjusteProductos.Clear();
        foreach (var item in data.Detalle)
            PreviewAjusteProductos.Add(item);

        MotivoAjusteTexto = string.Empty;
        ResumenPreviewAjuste = $"Ajuste #{data.HistorialId} aplicado a {data.ProductosAfectados} producto(s).";
        MensajeAjustePrecios = $"Precios actualizados correctamente ({data.ProductosAfectados} productos).";

        await CargarProductosAsync();
        await CargarHistorialAjustesPreciosAsync();
    }
}
