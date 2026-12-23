namespace SupermercadoERP.Application.Productos;

public record CrearProductoDto(
    long CategoriaId,
    string CodigoBarras,
    string Descripcion,
    string UnidadMedida,
    decimal PrecioVenta,
    decimal StockMinimo = 0m
);
