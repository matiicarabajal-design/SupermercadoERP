using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SupermercadoERP.Desktop.Services;

namespace SupermercadoERP.Desktop.ViewModels;

public partial class MainWindowViewModel
{
    public ObservableCollection<ImportarProductoFilaDto> PreviewImportacionCsv { get; } = new();

    [ObservableProperty]
    private string _rutaArchivoCsvProductos = string.Empty;

    [ObservableProperty]
    private bool _csvActualizarExistentes = true;

    [ObservableProperty]
    private bool _csvActualizarStock;

    [ObservableProperty]
    private string _resumenImportacionCsv = "Generá una plantilla o ingresá la ruta de un archivo CSV para previsualizar.";

    [ObservableProperty]
    private string _mensajeCsvProductos = string.Empty;

    [ObservableProperty]
    private string _exportCajasDesdeTexto = string.Empty;

    [ObservableProperty]
    private string _exportCajasHastaTexto = string.Empty;

    private static string ObtenerCarpetaExportaciones()
    {
        var carpeta = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SupermercadoERP",
            "exportaciones");
        Directory.CreateDirectory(carpeta);
        return carpeta;
    }

    [RelayCommand]
    private void AbrirCarpetaExportacionesCsv()
    {
        try
        {
            var carpeta = ObtenerCarpetaExportaciones();
            Process.Start(new ProcessStartInfo
            {
                FileName = carpeta,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MensajeCsvProductos = $"No se pudo abrir la carpeta: {ex.Message}";
        }
    }

    [RelayCommand]
    private void GenerarPlantillaProductosCsv()
    {
        MensajeCsvProductos = string.Empty;
        try
        {
            var carpeta = ObtenerCarpetaExportaciones();
            var ruta = Path.Combine(carpeta, "plantilla_productos.csv");

            var sb = new StringBuilder();
            sb.AppendLine("codigo_barras;descripcion;categoria;unidad_medida;precio_costo;precio_venta;iva_porcentaje;stock_minimo;stock_actual;activo");
            sb.AppendLine("7790001000011;Gaseosa Cola 2.25L;Bebidas;UN;1800.00;2500.00;21.00;10;24;SI");
            sb.AppendLine("7790001000028;Harina 000 1kg;Almacén;UN;720.00;1050.00;21.00;15;30;SI");

            File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(true));
            RutaArchivoCsvProductos = ruta;
            MensajeCsvProductos = $"Plantilla generada en: {ruta}";
        }
        catch (Exception ex)
        {
            MensajeCsvProductos = $"Error al generar plantilla: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ExportarProductosCsvAsync()
    {
        MensajeCsvProductos = string.Empty;
        var (ok, bytes, fileName, error) = await _api.ExportarProductosCsvAsync(sucursalId: 1);
        if (!ok || bytes is null)
        {
            MensajeCsvProductos = $"Error al exportar catálogo: {error}";
            return;
        }

        try
        {
            var carpeta = ObtenerCarpetaExportaciones();
            var nombre = string.IsNullOrWhiteSpace(fileName)
                ? $"productos_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
                : fileName;
            var ruta = Path.Combine(carpeta, nombre);
            File.WriteAllBytes(ruta, bytes);
            RutaArchivoCsvProductos = ruta;
            MensajeCsvProductos = $"Catálogo exportado en: {ruta}";
        }
        catch (Exception ex)
        {
            MensajeCsvProductos = $"Error al guardar CSV: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task PrevisualizarImportacionCsvAsync()
    {
        MensajeCsvProductos = string.Empty;
        var ruta = (RutaArchivoCsvProductos ?? string.Empty).Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta))
        {
            MensajeCsvProductos = "Indicá una ruta válida a un archivo .csv existente.";
            return;
        }

        string contenido;
        try
        {
            contenido = await File.ReadAllTextAsync(ruta, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            MensajeCsvProductos = $"No se pudo leer el archivo: {ex.Message}";
            return;
        }

        var req = new ImportarProductosCsvRequest(
            CsvContenido: contenido,
            SucursalId: 1,
            ActualizarExistentes: CsvActualizarExistentes,
            ActualizarStock: CsvActualizarStock
        );

        var (ok, data, error) = await _api.PreviewImportarProductosCsvAsync(req);
        if (!ok || data is null)
        {
            MensajeCsvProductos = $"Error en vista previa CSV: {error}";
            return;
        }

        PreviewImportacionCsv.Clear();
        foreach (var f in data.Detalle)
            PreviewImportacionCsv.Add(f);

        ResumenImportacionCsv =
            $"Vista previa — Crear: {data.Creados} | Actualizar: {data.Actualizados} | Omitir: {data.Omitidos} | Errores: {data.ConError} | Categorías nuevas: {data.CategoriasCreadas}";
    }

    [RelayCommand]
    private async Task ConfirmarImportacionCsvAsync()
    {
        MensajeCsvProductos = string.Empty;
        var ruta = (RutaArchivoCsvProductos ?? string.Empty).Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta))
        {
            MensajeCsvProductos = "Indicá una ruta válida a un archivo .csv existente.";
            return;
        }

        string contenido;
        try
        {
            contenido = await File.ReadAllTextAsync(ruta, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            MensajeCsvProductos = $"No se pudo leer el archivo: {ex.Message}";
            return;
        }

        var req = new ImportarProductosCsvRequest(
            CsvContenido: contenido,
            SucursalId: 1,
            ActualizarExistentes: CsvActualizarExistentes,
            ActualizarStock: CsvActualizarStock
        );

        var (ok, data, error) = await _api.ImportarProductosCsvAsync(req);
        if (!ok || data is null)
        {
            MensajeCsvProductos = $"Error al importar CSV: {error}";
            return;
        }

        PreviewImportacionCsv.Clear();
        foreach (var f in data.Detalle)
            PreviewImportacionCsv.Add(f);

        ResumenImportacionCsv =
            $"Importación completada — Creados: {data.Creados} | Actualizados: {data.Actualizados} | Omitidos: {data.Omitidos} | Errores: {data.ConError} | Categorías nuevas: {data.CategoriasCreadas}";
        MensajeCsvProductos = $"Importación finalizada ({data.Creados + data.Actualizados} producto(s) procesado(s)).";

        await CargarCategoriasAsync();
        await CargarProductosAsync();
        await ActualizarContadorStockBajoAsync();
    }

    [RelayCommand]
    private async Task ExportarCierresCajaCsvAsync()
    {
        MensajeCajaAvanzada = string.Empty;
        var desde = string.IsNullOrWhiteSpace(ExportCajasDesdeTexto) ? null : ExportCajasDesdeTexto.Trim();
        var hasta = string.IsNullOrWhiteSpace(ExportCajasHastaTexto) ? null : ExportCajasHastaTexto.Trim();

        var (ok, bytes, fileName, error) = await _api.ExportarCierresCajaCsvAsync(desde, hasta, limite: 500);
        if (!ok || bytes is null)
        {
            MensajeCajaAvanzada = $"Error al exportar cierres de caja: {error}";
            return;
        }

        try
        {
            var carpeta = ObtenerCarpetaExportaciones();
            var nombre = string.IsNullOrWhiteSpace(fileName)
                ? $"cierres_caja_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
                : fileName;
            var ruta = Path.Combine(carpeta, nombre);
            File.WriteAllBytes(ruta, bytes);
            MensajeCajaAvanzada = $"Cierres exportados en: {ruta}";
        }
        catch (Exception ex)
        {
            MensajeCajaAvanzada = $"Error al guardar CSV de cierres: {ex.Message}";
        }
    }
}
