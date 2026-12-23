namespace SupermercadoERP.Application.Productos;

public record AjustePreciosRequestDto(
    string Alcance,        // "TODOS", "CATEGORIA", "PROVEEDOR"
    long? CategoriaId,
    long? ProveedorId,
    decimal Porcentaje,    // Ej: 15 = +15%, -10 = -10%
    decimal Redondeo,      // 0 = sin redondeo, 1, 10, 50, 100
    string? Motivo
);

public record PreviewAjusteProductoDto(
    long ProductoId,
    string CodigoBarras,
    string Descripcion,
    decimal PrecioActual,
    decimal PrecioNuevo
);

public record AjustePreciosResultadoDto(
    int ProductosAfectados,
    long HistorialId,
    List<PreviewAjusteProductoDto> Detalle
);

public record HistorialAjustePreciosDto(
    long Id,
    string Usuario,
    string Alcance,
    string? FiltroNombre,
    decimal Porcentaje,
    decimal Redondeo,
    int ProductosAfectados,
    string? Motivo,
    DateTimeOffset CreadoEn
);
