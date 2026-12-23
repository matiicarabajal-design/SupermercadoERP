namespace SupermercadoERP.Application.Cajas;

public record AbrirCajaDto(
    long SucursalId,
    long UsuarioId,
    short NumeroCaja,
    decimal MontoInicial
);
