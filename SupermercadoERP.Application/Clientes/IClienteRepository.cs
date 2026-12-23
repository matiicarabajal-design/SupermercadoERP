namespace SupermercadoERP.Application.Clientes;

public interface IClienteRepository
{
    Task<List<ClienteDto>> ObtenerTodosAsync(bool incluirInactivos = false, string? buscar = null);
    Task<ClienteDto?> ObtenerPorIdAsync(long id);
    Task<long> CrearAsync(CrearClienteDto dto);
    Task<bool> ActualizarAsync(long id, ActualizarClienteDto dto);
    Task<bool> EliminarAsync(long id);
    Task<List<MovimientoCuentaCorrienteDto>> ObtenerMovimientosAsync(long clienteId, int limite = 100);
    Task<MovimientoClienteResultadoDto> RegistrarPagoAsync(RegistrarPagoClienteDto dto);
    Task<MovimientoClienteResultadoDto> AjustarSaldoAsync(long clienteId, long usuarioId, string tipo, decimal monto, string descripcion);
    Task<ResumenCuentaCorrienteDto> ObtenerResumenAsync();
}
