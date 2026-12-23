namespace SupermercadoERP.Application.Compras;

public interface ICompraRepository
{
    Task<List<CompraResumenDto>> ObtenerRecientesAsync(int limite = 50);
    Task<long> RegistrarCompraAsync(RegistrarCompraDto dto);
}
