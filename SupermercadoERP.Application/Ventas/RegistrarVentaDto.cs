namespace SupermercadoERP.Application.Ventas;

public record RegistrarVentaItemDto(
    long ProductoId,
    decimal Cantidad,
    decimal PrecioUnitario,
    decimal CostoUnitario,
    decimal IvaPorcentaje,
    decimal Descuento = 0m
);

public record RegistrarVentaPagoDto(
    short MedioPagoId,
    decimal Monto,
    string? Referencia
);

public record RegistrarVentaDto(
    long SucursalId,
    long CajaId,
    long UsuarioId,
    Guid IdempotencyKey,
    decimal Descuento,
    List<RegistrarVentaItemDto> Items,
    List<RegistrarVentaPagoDto> Pagos,
    long? ClienteId = null
);
