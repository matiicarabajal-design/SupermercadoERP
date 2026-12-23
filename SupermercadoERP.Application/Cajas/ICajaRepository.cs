using SupermercadoERP.Domain.Entities;

namespace SupermercadoERP.Application.Cajas;

public interface ICajaRepository
{
    Task<Caja?> ObtenerPorIdAsync(long id);
    Task<Caja?> ObtenerAbiertaAsync(long sucursalId, short numeroCaja);
    Task<Caja?> ObtenerAbiertaPorUsuarioAsync(long usuarioId);
    Task<long> AbrirAsync(AbrirCajaDto dto);
    Task<CierreCajaResultadoDto?> CerrarAsync(long id, decimal montoCierre);
    Task<long> RegistrarMovimientoAsync(RegistrarMovimientoCajaDto dto);
    Task<List<MovimientoCajaDto>> ObtenerMovimientosAsync(long cajaId);
    Task<ArqueoCajaDto?> ObtenerArqueoAsync(long cajaId);
    Task<List<CajaResumenDto>> ObtenerHistorialAsync(int limite = 30);
    Task<List<CierreCajaExportCsvDto>> ObtenerCierresParaExportarAsync(DateOnly? desde = null, DateOnly? hasta = null, int limite = 200);
}
