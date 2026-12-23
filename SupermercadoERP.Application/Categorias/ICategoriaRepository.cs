using SupermercadoERP.Domain.Entities;

namespace SupermercadoERP.Application.Categorias;

public interface ICategoriaRepository
{
    Task<List<Categoria>> ObtenerTodasAsync();
    Task<Categoria?> ObtenerPorIdAsync(long id);
    Task<long> CrearAsync(CrearCategoriaDto dto);
    Task<bool> ActualizarAsync(long id, ActualizarCategoriaDto dto);
    Task<bool> EliminarAsync(long id);
}
