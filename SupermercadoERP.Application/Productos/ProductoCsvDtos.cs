namespace SupermercadoERP.Application.Productos;

public record ProductoExportCsvDto(
    long Id,
    string CodigoBarras,
    string Descripcion,
    string Categoria,
    string UnidadMedida,
    decimal PrecioCosto,
    decimal PrecioVenta,
    decimal IvaPorcentaje,
    decimal StockMinimo,
    decimal StockActual,
    bool Activo
);

public record ImportarProductosCsvRequestDto(
    string CsvContenido,
    long SucursalId = 1,
    bool ActualizarExistentes = true,
    bool ActualizarStock = false
);

public record ImportarProductoFilaDto(
    int Fila,
    string Accion,
    string CodigoBarras,
    string Descripcion,
    string Categoria,
    bool CategoriaNueva,
    string UnidadMedida,
    decimal PrecioCosto,
    decimal PrecioVenta,
    decimal IvaPorcentaje,
    decimal StockMinimo,
    decimal? StockNuevo,
    bool Activo,
    string? Error
);

public record ImportarProductosResultadoDto(
    int Creados,
    int Actualizados,
    int Omitidos,
    int ConError,
    int CategoriasCreadas,
    List<ImportarProductoFilaDto> Detalle
);
