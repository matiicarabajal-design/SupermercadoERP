namespace SupermercadoERP.Application.Proveedores;

public interface IProveedorRepository
{
    Task<List<ProveedorDto>> ObtenerTodosAsync();
    Task<ProveedorDto?> ObtenerPorIdAsync(long id);
    Task<long> CrearAsync(CrearProveedorDto dto);
    Task<bool> ActualizarAsync(long id, ActualizarProveedorDto dto);
    Task<bool> EliminarAsync(long id);
}
