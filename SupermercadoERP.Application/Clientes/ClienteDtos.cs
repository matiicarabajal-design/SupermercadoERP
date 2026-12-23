namespace SupermercadoERP.Application.Clientes;

public record ClienteDto(
    long Id,
    string Nombre,
    string? DniCuit,
    string? Telefono,
    string? Email,
    string? Direccion,
    decimal LimiteCredito,
    decimal SaldoActual,
    bool Activo,
    DateTimeOffset CreadoEn
);

public record CrearClienteDto(
    string Nombre,
    string? DniCuit,
    string? Telefono,
    string? Email,
    string? Direccion,
    decimal LimiteCredito
);

public record ActualizarClienteDto(
    string Nombre,
    string? DniCuit,
    string? Telefono,
    string? Email,
    string? Direccion,
    decimal LimiteCredito,
    bool Activo
);

public record MovimientoCuentaCorrienteDto(
    long Id,
    long ClienteId,
    long? VentaId,
    long? CajaId,
    string Usuario,
    string? MedioPago,
    string Tipo,
    decimal Monto,
    decimal SaldoAnterior,
    decimal SaldoPosterior,
    string Descripcion,
    DateTimeOffset CreadoEn
);

public record RegistrarPagoClienteRequestDto(
    decimal Monto,
    short MedioPagoId,
    long? CajaId,
    string? Descripcion
);

public record RegistrarPagoClienteDto(
    long ClienteId,
    long UsuarioId,
    decimal Monto,
    short MedioPagoId,
    long? CajaId,
    string? Descripcion
);

public record AjustarSaldoClienteRequestDto(
    string Tipo,
    decimal Monto,
    string Descripcion
);

public record MovimientoClienteResultadoDto(
    long MovimientoId,
    long ClienteId,
    decimal SaldoAnterior,
    decimal SaldoPosterior
);

public record ResumenCuentaCorrienteDto(
    int TotalClientesActivos,
    int ClientesConDeuda,
    decimal DeudaTotal
);
