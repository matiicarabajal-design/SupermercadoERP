namespace SupermercadoERP.Domain.Entities;

public class Stock
{
    public long SucursalId { get; set; }
    public long ProductoId { get; set; }
    public decimal Cantidad { get; set; }
    public decimal StockMinimo { get; set; }
    public DateTimeOffset ActualizadoEn { get; set; }
}
