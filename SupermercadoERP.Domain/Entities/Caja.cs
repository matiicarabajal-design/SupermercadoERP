namespace SupermercadoERP.Domain.Entities;

public class Caja
{
    public long Id { get; set; }
    public long SucursalId { get; set; }
    public long UsuarioId { get; set; }
    public short NumeroCaja { get; set; }
    public string Estado { get; set; } = string.Empty;
    public decimal MontoInicial { get; set; }
    public decimal? MontoCierre { get; set; }
    public decimal? Diferencia { get; set; }
    public DateTimeOffset AbiertaEn { get; set; }
    public DateTimeOffset? CerradaEn { get; set; }
}