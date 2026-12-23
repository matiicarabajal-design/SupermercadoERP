namespace SupermercadoERP.Application.Stock;

public record RegistrarMovimientoStockDto(
    long SucursalId,
    long ProductoId,
    long UsuarioId,
    string Tipo,
    decimal Cantidad,
    long? ReferenciaId,
    string? Motivo
    
    );
    