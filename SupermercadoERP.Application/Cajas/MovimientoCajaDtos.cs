namespace SupermercadoERP.Application.Cajas;

public record CrearMovimientoCajaRequestDto(
    string Tipo,
    string Categoria,
    decimal Monto,
    string Descripcion
);

public record RegistrarMovimientoCajaDto(
    long CajaId,
    long UsuarioId,
    string Tipo,
    string Categoria,
    decimal Monto,
    string Descripcion
);

public record MovimientoCajaDto(
    long Id,
    long CajaId,
    string Usuario,
    string Tipo,
    string Categoria,
    decimal Monto,
    string Descripcion,
    DateTimeOffset CreadoEn
);

public record ArqueoMedioPagoDto(
    short MedioPagoId,
    string MedioPago,
    decimal Ventas,
    decimal Devoluciones,
    decimal Neto
);

public record ArqueoCajaDto(
    long CajaId,
    long SucursalId,
    short NumeroCaja,
    string Usuario,
    string Estado,
    decimal MontoInicial,
    decimal VentasEfectivo,
    decimal DevolucionesEfectivo,
    decimal IngresosManuales,
    decimal EgresosManuales,
    decimal MontoEsperadoEfectivo,
    decimal? MontoCierre,
    decimal? Diferencia,
    decimal TotalVentasNeto,
    DateTimeOffset AbiertaEn,
    DateTimeOffset? CerradaEn,
    List<ArqueoMedioPagoDto> MediosPago,
    List<MovimientoCajaDto> Movimientos,
    decimal CobrosCuentaCorrienteEfectivo = 0m
);

public record CajaResumenDto(
    long Id,
    long SucursalId,
    short NumeroCaja,
    string Usuario,
    string Estado,
    decimal MontoInicial,
    decimal? MontoCierre,
    decimal? Diferencia,
    DateTimeOffset AbiertaEn,
    DateTimeOffset? CerradaEn
);
