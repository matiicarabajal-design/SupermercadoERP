namespace SupermercadoERP.Application.Compras;

public record CompraItemDto(
    long ProductoId,
    decimal Cantidad,
    decimal CostoUnitario
);

public record RegistrarCompraDto(
    long SucursalId,
    long ProveedorId,
    long UsuarioId,
    string? NumeroComprobante,
    string? Observaciones,
    List<CompraItemDto> Items
);

public record CompraResumenDto(
    long Id,
    long ProveedorId,
    string ProveedorNombre,
    string? NumeroComprobante,
    decimal Total,
    DateTimeOffset CreadoEn
);
