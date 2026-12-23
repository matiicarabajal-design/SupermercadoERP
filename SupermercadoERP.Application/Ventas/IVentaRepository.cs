namespace SupermercadoERP.Application.Ventas;

public interface IVentaRepository
{
    Task<long> RegistrarVentaAsync(RegistrarVentaDto dto);
    Task<VentaDetalleDto?> ObtenerPorIdAsync(long id);
    Task<List<VentaResumenDto>> ObtenerRecientesAsync(int limite = 50);
    Task<bool> AnularVentaAsync(long id, long usuarioId, string? motivo = null);
    Task<RegistrarDevolucionResultadoDto> RegistrarDevolucionAsync(RegistrarDevolucionDto dto);
    Task<List<DevolucionResumenDto>> ObtenerDevolucionesPorVentaAsync(long ventaId);
}
