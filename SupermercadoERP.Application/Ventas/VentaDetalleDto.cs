namespace SupermercadoERP.Application.Ventas;

public record VentaItemDetalleDto(
    long ProductoId,
    string DescripcionProducto,
    decimal Cantidad,
    decimal PrecioUnitario,
    decimal Subtotal,
    decimal Descuento = 0m,
    decimal CantidadDevuelta = 0m
);

public record VentaPagoDetalleDto(
    short MedioPagoId,
    string MedioPago,
    decimal Monto,
    string? Referencia
);

public record VentaDetalleDto(
    long Id,
    long SucursalId,
    long CajaId,
    long UsuarioId,
    decimal Subtotal,
    decimal Descuento,
    decimal Total,
    string Estado,
    string EstadoFiscal,
    DateTimeOffset CreadoEn,
    List<VentaItemDetalleDto> Items,
    List<VentaPagoDetalleDto> Pagos,
    string? MotivoAnulacion = null,
    DateTimeOffset? AnuladaEn = null,
    string? AnuladaPorUsuario = null,
    decimal TotalDevuelto = 0m,
    long? ClienteId = null,
    string? ClienteNombre = null
);
