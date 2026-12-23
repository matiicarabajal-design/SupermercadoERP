using SupermercadoERP.Domain.Entities;

namespace SupermercadoERP.Application.Stock;

public interface IStockRepository
{
    Task<Domain.Entities.Stock?> ObtenerStockAsync(long sucursalId, long productoId);
    Task<List<MovimientoStock>> ObtenerMovimientosPorProductoAsync(long productoId);
    Task<long> RegistrarMovimientoAsync(RegistrarMovimientoStockDto dto);
    
}