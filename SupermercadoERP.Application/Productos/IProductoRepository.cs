using SupermercadoERP.Domain.Entities;

namespace SupermercadoERP.Application.Productos;

public interface IProductoRepository
{
    Task<List<Producto>> ObtenerTodosAsync();
    Task<Producto?> ObtenerPorIdAsync(long id);
    Task<Producto?> ObtenerPorCodigoBarrasAsync(string codigoBarras);
    Task<long> CrearAsync(CrearProductoDto dto);
    Task<bool> ActualizarAsync(long id, ActualizarProductoDto dto);
    Task<bool> ActualizarStockMinimoAsync(long id, decimal stockMinimo);
    Task<bool> EliminarAsync(long id);
    Task<List<PreviewAjusteProductoDto>> PreviewAjustePreciosAsync(AjustePreciosRequestDto dto);
    Task<AjustePreciosResultadoDto> AjustarPreciosAsync(long usuarioId, AjustePreciosRequestDto dto);
    Task<List<HistorialAjustePreciosDto>> ObtenerHistorialAjustesAsync(int limite = 30);
    Task<List<ProductoExportCsvDto>> ObtenerParaExportarCsvAsync(long sucursalId = 1);
    Task<ImportarProductosResultadoDto> PreviewImportarCsvAsync(ImportarProductosCsvRequestDto dto);
    Task<ImportarProductosResultadoDto> ImportarCsvAsync(long usuarioId, ImportarProductosCsvRequestDto dto);
}
