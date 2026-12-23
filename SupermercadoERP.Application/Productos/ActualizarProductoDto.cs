namespace SupermercadoERP.Application.Productos;

public record ActualizarProductoDto(
    long CategoriaId,
    string CodigoBarras,
    string Descripcion,
    string UnidadMedida,
    decimal PrecioVenta,
    bool Activo,
    decimal StockMinimo = 0m
);

public record ActualizarStockMinimoDto(decimal StockMinimo);
