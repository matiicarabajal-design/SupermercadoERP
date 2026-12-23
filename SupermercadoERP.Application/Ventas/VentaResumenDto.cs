namespace SupermercadoERP.Application.Ventas;

public record VentaResumenDto(
    long Id,
    long SucursalId,
    long CajaId,
    long UsuarioId,
    decimal Subtotal,
    decimal Descuento,
    decimal Total,
    string Estado,
    DateTimeOffset CreadoEn
);
