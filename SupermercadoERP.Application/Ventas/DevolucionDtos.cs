namespace SupermercadoERP.Application.Ventas;

public record AnularVentaRequestDto(
    string? Motivo
);

public record RegistrarDevolucionItemDto(
    long ProductoId,
    decimal Cantidad
);

public record RegistrarDevolucionDto(
    long VentaId,
    long? CajaId,
    long UsuarioId,
    short MedioPagoId,
    string Motivo,
    List<RegistrarDevolucionItemDto> Items
);

public record DevolucionItemDetalleDto(
    long ProductoId,
    string DescripcionProducto,
    decimal Cantidad,
    decimal PrecioUnitario,
    decimal MontoReintegrado
);

public record DevolucionResumenDto(
    long Id,
    long VentaId,
    long? CajaId,
    string Usuario,
    string MedioPago,
    decimal TotalReintegrado,
    string Motivo,
    DateTimeOffset CreadoEn,
    List<DevolucionItemDetalleDto> Items
);

public record RegistrarDevolucionResultadoDto(
    long Id,
    long VentaId,
    decimal TotalReintegrado
);
