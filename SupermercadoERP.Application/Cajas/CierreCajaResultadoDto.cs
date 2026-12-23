namespace SupermercadoERP.Application.Cajas;

public record CierreCajaResultadoDto(
    long CajaId,
    decimal MontoInicial,
    decimal VentasEfectivo,
    decimal MontoEsperado,
    decimal MontoCierre,
    decimal Diferencia,
    decimal DevolucionesEfectivo = 0m,
    decimal IngresosManuales = 0m,
    decimal EgresosManuales = 0m,
    List<ArqueoMedioPagoDto>? MediosPago = null,
    decimal CobrosCuentaCorrienteEfectivo = 0m
);
