namespace SupermercadoERP.Application.Reportes;

public record VentaPorMedioPagoDto(
    string MedioPago,
    int CantidadPagos,
    decimal Total
);

public record ResumenVentasDiarioDto(
    DateOnly Fecha,
    int CantidadVentas,
    int CantidadAnuladas,
    decimal TotalVendido,
    List<VentaPorMedioPagoDto> PorMedioPago
);

public record StockBajoDto(
    long ProductoId,
    string? CodigoBarras,
    string Descripcion,
    decimal CantidadActual,
    decimal StockMinimo,
    decimal Faltante = 0m,
    decimal UltimoCosto = 0m,
    long? UltimoProveedorId = null,
    string? UltimoProveedorNombre = null
);
