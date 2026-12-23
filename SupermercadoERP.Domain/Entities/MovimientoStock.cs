namespace SupermercadoERP.Domain.Entities;

public class MovimientoStock
{
    public long Id { get; set; }
    public long SucursalId { get; set; }
    public long ProductoId { get; set; }
    public long UsuarioId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public decimal Cantidad { get; set; }
    public long? ReferenciaId { get; set; }
    public string? Motivo { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
}