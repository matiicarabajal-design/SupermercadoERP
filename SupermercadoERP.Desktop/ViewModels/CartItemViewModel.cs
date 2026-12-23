using System;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SupermercadoERP.Desktop.ViewModels;

public partial class CartItemViewModel : ObservableObject
{
    public long ProductoId { get; init; }
    public string Descripcion { get; init; } = string.Empty;
    public decimal PrecioUnitario { get; init; }
    public decimal CostoUnitario { get; init; }
    public decimal IvaPorcentaje { get; init; }
    public Action? OnChanged { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ImporteBruto))]
    [NotifyPropertyChangedFor(nameof(Subtotal))]
    private decimal _cantidad = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Descuento))]
    [NotifyPropertyChangedFor(nameof(Subtotal))]
    private string _descuentoTexto = "0";

    public decimal ImporteBruto => Cantidad * PrecioUnitario;

    public decimal Descuento
    {
        get
        {
            if (string.IsNullOrWhiteSpace(DescuentoTexto))
                return 0m;

            return decimal.TryParse(
                DescuentoTexto.Replace(',', '.'),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out var v) && v > 0m ? v : 0m;
        }
    }

    public decimal Subtotal => Math.Max(0m, ImporteBruto - Descuento);

    public bool TieneDescuentoValido(out decimal descuento)
    {
        if (string.IsNullOrWhiteSpace(DescuentoTexto))
        {
            descuento = 0m;
            return true;
        }

        if (!decimal.TryParse(
                DescuentoTexto.Replace(',', '.'),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out var v) || v < 0m)
        {
            descuento = 0m;
            return false;
        }

        descuento = v;
        return v <= ImporteBruto;
    }

    partial void OnCantidadChanged(decimal value) => OnChanged?.Invoke();
    partial void OnDescuentoTextoChanged(string value) => OnChanged?.Invoke();
}
