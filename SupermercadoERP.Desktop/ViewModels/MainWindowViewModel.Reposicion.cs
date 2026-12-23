using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SupermercadoERP.Desktop.Services;

namespace SupermercadoERP.Desktop.ViewModels;

public record FiltroProveedorReposicion(long? ProveedorId, string Etiqueta);

public partial class FaltanteReposicionItemViewModel : ObservableObject
{
    public long ProductoId { get; init; }
    public string CodigoBarras { get; init; } = string.Empty;
    public string Descripcion { get; init; } = string.Empty;
    public decimal CantidadActual { get; init; }
    public decimal StockMinimo { get; init; }
    public decimal Faltante { get; init; }
    public decimal UltimoCosto { get; init; }
    public long? UltimoProveedorId { get; init; }
    public string UltimoProveedorNombre { get; init; } = "Sin compras previas";

    [ObservableProperty]
    private string _cantidadPedirTexto = "1";

    public bool TryObtenerCantidadPedir(out decimal cantidad)
    {
        if (string.IsNullOrWhiteSpace(CantidadPedirTexto))
        {
            cantidad = 0m;
            return true;
        }

        if (!decimal.TryParse(
                CantidadPedirTexto.Replace(',', '.'),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out var v) || v < 0m)
        {
            cantidad = 0m;
            return false;
        }

        cantidad = v;
        return true;
    }
}

public partial class MainWindowViewModel
{
    // --- Edición de stock mínimo ---
    [ObservableProperty]
    private string _prodStockMinimoTexto = "0";

    [ObservableProperty]
    private string _stockMinimoEditTexto = "0";

    // --- Contador de alertas en sidebar ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoBotonReportes))]
    private int _stockBajoCount;

    public string TextoBotonReportes => StockBajoCount > 0
        ? $"  Reportes y Alertas ({StockBajoCount})"
        : "  Reportes y Alertas";

    // --- Faltantes y Reposición ---
    public ObservableCollection<FiltroProveedorReposicion> FiltrosProveedorReposicion { get; } = new();
    public ObservableCollection<FaltanteReposicionItemViewModel> ItemsReposicion { get; } = new();

    private List<StockBajoDto> _stockBajoCache = new();

    [ObservableProperty]
    private FiltroProveedorReposicion? _filtroProveedorReposicionSeleccionado;

    [ObservableProperty]
    private bool _incluirSinMinimoReposicion;

    [ObservableProperty]
    private string _mensajeReposicion = string.Empty;

    [ObservableProperty]
    private int _reportesTabIndex;

    public bool HayItemsReposicion => ItemsReposicion.Count > 0;

    partial void OnFiltroProveedorReposicionSeleccionadoChanged(FiltroProveedorReposicion? value)
    {
        AplicarFiltroReposicion();
    }

    partial void OnIncluirSinMinimoReposicionChanged(bool value)
    {
        if (MostrarPanelReportes)
            _ = CargarStockBajoReposicionAsync();
    }

    private async Task ActualizarContadorStockBajoAsync()
    {
        if (!EsAdmin) return;
        var bajos = await _api.ObtenerStockBajoAsync(1, incluirSinMinimo: false);
        StockBajoCount = bajos.Count;
    }

    [RelayCommand]
    private async Task CargarStockBajoReposicionAsync()
    {
        MensajeReposicion = string.Empty;
        var bajos = await _api.ObtenerStockBajoAsync(1, IncluirSinMinimoReposicion);
        _stockBajoCache = bajos;

        StockBajo.Clear();
        foreach (var item in bajos)
            StockBajo.Add(item);

        StockBajoCount = IncluirSinMinimoReposicion
            ? bajos.Count(x => x.StockMinimo > 0m && x.CantidadActual <= x.StockMinimo)
            : bajos.Count;

        var selPrevio = FiltroProveedorReposicionSeleccionado?.ProveedorId;
        FiltrosProveedorReposicion.Clear();
        FiltrosProveedorReposicion.Add(new(null, "Todos los proveedores"));

        var provs = bajos
            .Where(b => b.UltimoProveedorId.HasValue)
            .GroupBy(b => b.UltimoProveedorId!.Value)
            .Select(g => new FiltroProveedorReposicion(g.Key, g.First().UltimoProveedorNombre ?? $"Proveedor #{g.Key}"))
            .OrderBy(p => p.Etiqueta);

        foreach (var p in provs)
            FiltrosProveedorReposicion.Add(p);

        if (bajos.Any(b => !b.UltimoProveedorId.HasValue))
            FiltrosProveedorReposicion.Add(new(-1L, "Sin proveedor previo"));

        FiltroProveedorReposicionSeleccionado =
            FiltrosProveedorReposicion.FirstOrDefault(f => f.ProveedorId == selPrevio)
            ?? FiltrosProveedorReposicion[0];

        AplicarFiltroReposicion();
    }

    private void AplicarFiltroReposicion()
    {
        ItemsReposicion.Clear();
        var filtroId = FiltroProveedorReposicionSeleccionado?.ProveedorId;

        var filtrados = _stockBajoCache.Where(b => filtroId switch
        {
            null => true,
            -1L => !b.UltimoProveedorId.HasValue,
            _ => b.UltimoProveedorId == filtroId
        });

        foreach (var b in filtrados)
        {
            var sug = b.Faltante > 0m ? b.Faltante : 1m;
            ItemsReposicion.Add(new FaltanteReposicionItemViewModel
            {
                ProductoId = b.ProductoId,
                CodigoBarras = b.CodigoBarras ?? string.Empty,
                Descripcion = b.Descripcion,
                CantidadActual = b.CantidadActual,
                StockMinimo = b.StockMinimo,
                Faltante = b.Faltante,
                UltimoCosto = b.UltimoCosto,
                UltimoProveedorId = b.UltimoProveedorId,
                UltimoProveedorNombre = string.IsNullOrWhiteSpace(b.UltimoProveedorNombre)
                    ? "Sin compras previas"
                    : b.UltimoProveedorNombre,
                CantidadPedirTexto = sug.ToString("0.###", CultureInfo.InvariantCulture)
            });
        }

        OnPropertyChanged(nameof(HayItemsReposicion));
    }

    [RelayCommand]
    private void IrAPestanaReposicion()
    {
        ReportesTabIndex = 1;
    }

    [RelayCommand]
    private async Task GuardarStockMinimoAsync()
    {
        MensajeStock = string.Empty;
        if (!EsAdmin)
        {
            MensajeStock = "Solo un ADMIN puede modificar el stock mínimo.";
            return;
        }

        if (StockProductoSeleccionado is null)
        {
            MensajeStock = "Seleccioná un producto primero.";
            return;
        }

        if (!TryParseDecimal(StockMinimoEditTexto, out var minimo) || minimo < 0m)
        {
            MensajeStock = "El stock mínimo debe ser un número mayor o igual a 0.";
            return;
        }

        var prodId = StockProductoSeleccionado.Id;
        var (ok, error) = await _api.ActualizarStockMinimoAsync(prodId, minimo);
        if (!ok)
        {
            MensajeStock = $"No se pudo actualizar el stock mínimo: {error}";
            return;
        }

        await CargarProductosAsync();
        StockProductoSeleccionado = Productos.FirstOrDefault(p => p.Id == prodId);
        await ActualizarContadorStockBajoAsync();
        MensajeStock = $"Stock mínimo actualizado a {minimo:0.###}.";
    }

    [RelayCommand]
    private async Task CargarReposicionEnComprasAsync()
    {
        MensajeReposicion = string.Empty;
        if (ItemsReposicion.Count == 0)
        {
            MensajeReposicion = "No hay faltantes para cargar con el filtro actual.";
            return;
        }

        var seleccion = new List<(FaltanteReposicionItemViewModel Item, decimal Cantidad)>();
        foreach (var row in ItemsReposicion)
        {
            if (!row.TryObtenerCantidadPedir(out var cant))
            {
                MensajeReposicion = $"Cantidad inválida en '{row.Descripcion}'.";
                return;
            }
            if (cant > 0m)
                seleccion.Add((row, cant));
        }

        if (seleccion.Count == 0)
        {
            MensajeReposicion = "Indicá una cantidad mayor a 0 en al menos un producto.";
            return;
        }

        var filtroProvId = FiltroProveedorReposicionSeleccionado?.ProveedorId;
        long? provSugeridoId = (filtroProvId.HasValue && filtroProvId.Value > 0)
            ? filtroProvId.Value
            : seleccion.FirstOrDefault(x => x.Item.UltimoProveedorId.HasValue).Item?.UltimoProveedorId;

        CerrarTodosLosModales();
        MensajeCompras = string.Empty;
        MensajeProveedor = string.Empty;
        CompraNumeroComprobante = string.Empty;
        CompraCantidadTexto = "1";
        CompraCostoTexto = string.Empty;
        LimpiarFormProveedor();

        await CargarProductosAsync();
        await CargarProveedoresAsync();
        await CargarComprasRecientesAsync();

        ItemsCompra.Clear();
        foreach (var (item, cant) in seleccion)
        {
            ItemsCompra.Add(new CompraItemPos(
                item.ProductoId,
                item.Descripcion,
                cant,
                item.UltimoCosto));
        }

        TotalCompra = ItemsCompra.Sum(i => i.Subtotal);
        CompraProveedorSeleccionado = provSugeridoId.HasValue
            ? Proveedores.FirstOrDefault(p => p.Id == provSugeridoId.Value) ?? Proveedores.FirstOrDefault()
            : Proveedores.FirstOrDefault();
        CompraProductoSeleccionado = Productos.FirstOrDefault();
        MostrarPanelCompras = true;

        MensajeCompras = $"Se precargaron {seleccion.Count} producto(s) desde Faltantes. Verificá proveedor, cantidades y costos antes de confirmar.";
    }

    [RelayCommand]
    private void ExportarPedidoReposicionCsv()
    {
        MensajeReposicion = string.Empty;
        if (ItemsReposicion.Count == 0)
        {
            MensajeReposicion = "No hay faltantes para exportar.";
            return;
        }

        try
        {
            var carpeta = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SupermercadoERP",
                "reportes");
            Directory.CreateDirectory(carpeta);

            var nombreArchivo = $"pedido_reposicion_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            var ruta = Path.Combine(carpeta, nombreArchivo);

            var sb = new StringBuilder();
            sb.AppendLine("CodigoBarras;Descripcion;StockActual;StockMinimo;Faltante;CantidadAPedir;UltimoCosto;ProveedorHabitual");

            foreach (var row in ItemsReposicion)
            {
                row.TryObtenerCantidadPedir(out var cantPedir);
                var desc = row.Descripcion.Replace(';', ',');
                var prov = row.UltimoProveedorNombre.Replace(';', ',');
                sb.AppendLine(string.Join(";",
                    row.CodigoBarras,
                    desc,
                    row.CantidadActual.ToString("0.###", CultureInfo.InvariantCulture),
                    row.StockMinimo.ToString("0.###", CultureInfo.InvariantCulture),
                    row.Faltante.ToString("0.###", CultureInfo.InvariantCulture),
                    cantPedir.ToString("0.###", CultureInfo.InvariantCulture),
                    row.UltimoCosto.ToString("0.00", CultureInfo.InvariantCulture),
                    prov));
            }

            File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(true));
            MensajeReposicion = $"Pedido exportado en: {ruta}";
        }
        catch (Exception ex)
        {
            MensajeReposicion = $"Error al exportar CSV: {ex.Message}";
        }
    }
}
