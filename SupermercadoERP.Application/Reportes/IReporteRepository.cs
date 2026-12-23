namespace SupermercadoERP.Application.Reportes;

public interface IReporteRepository
{
    Task<ResumenVentasDiarioDto> ObtenerResumenDiarioAsync(DateOnly fecha);
    Task<List<StockBajoDto>> ObtenerStockBajoAsync(long sucursalId = 1, bool incluirSinMinimo = false);
}
