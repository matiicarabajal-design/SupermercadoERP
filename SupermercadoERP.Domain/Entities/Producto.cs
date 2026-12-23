namespace SupermercadoERP.Domain.Entities;

public class Producto
{
    public long Id { get; set; }
    public long CategoriaId { get; set; }
    public string CodigoBarras { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string UnidadMedida { get; set; } = "UN";
    public decimal PrecioVenta { get; set; }
    public decimal PrecioCosto { get; set; }
    public decimal IvaPorcentaje { get; set; } = 21m;
    public decimal StockMinimo { get; set; }
    public bool Activo { get; set; } = true;
}
