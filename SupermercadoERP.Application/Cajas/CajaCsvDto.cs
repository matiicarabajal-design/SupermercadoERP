namespace SupermercadoERP.Application.Cajas;

public record CierreCajaExportCsvDto(
    long CajaId,
    long SucursalId,
    short NumeroCaja,
    string Usuario,
    string Estado,
    DateTimeOffset AbiertaEn,
    DateTimeOffset? CerradaEn,
    decimal MontoInicial,
    decimal VentasEfectivo,
    decimal DevolucionesEfectivo,
    decimal CobrosCuentaCorrienteEfectivo,
    decimal IngresosManuales,
    decimal EgresosManuales,
    decimal MontoEsperadoEfectivo,
    decimal? MontoCierre,
    decimal? Diferencia,
    decimal DebitoNeto,
    decimal CreditoNeto,
    decimal QrNeto,
    decimal TransferenciaNeto,
    decimal CuentaCorrienteNeto,
    decimal TotalVentasNeto
);
