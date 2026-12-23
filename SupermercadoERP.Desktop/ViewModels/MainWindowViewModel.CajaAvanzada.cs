using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SupermercadoERP.Desktop.Services;

namespace SupermercadoERP.Desktop.ViewModels;

public partial class MainWindowViewModel
{
    public ObservableCollection<string> TiposMovimientoCaja { get; } = new()
    {
        "EGRESO",
        "INGRESO"
    };

    public ObservableCollection<string> CategoriasMovimientoCaja { get; } = new()
    {
        "RETIRO",
        "PROVEEDOR",
        "GASTO",
        "OTRO"
    };

    public ObservableCollection<MovimientoCajaDto> MovimientosCajaActual { get; } = new();
    public ObservableCollection<CajaResumenDto> HistorialCajas { get; } = new();

    [ObservableProperty]
    private string _tipoMovimientoCajaSeleccionado = "EGRESO";

    [ObservableProperty]
    private string _categoriaMovimientoCajaSeleccionada = "RETIRO";

    [ObservableProperty]
    private string _montoMovimientoCajaTexto = string.Empty;

    [ObservableProperty]
    private string _descripcionMovimientoCajaTexto = string.Empty;

    [ObservableProperty]
    private string _mensajeCajaAvanzada = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayArqueoCajaActual))]
    private ArqueoCajaDto? _arqueoCajaActual;

    [ObservableProperty]
    private ArqueoCajaDto? _arqueoSeleccionado;

    public bool HayArqueoCajaActual => HayCajaAbierta && ArqueoCajaActual is not null;

    public bool PuedeRegistrarMovimientoCaja =>
        HayCajaAbierta && !CajaPerteneceAOtroUsuario && CajaActual is not null;

    partial void OnTipoMovimientoCajaSeleccionadoChanged(string value)
    {
        CategoriasMovimientoCaja.Clear();
        if (string.Equals(value, "INGRESO", StringComparison.OrdinalIgnoreCase))
        {
            CategoriasMovimientoCaja.Add("REFUERZO");
            CategoriasMovimientoCaja.Add("OTRO");
        }
        else
        {
            CategoriasMovimientoCaja.Add("RETIRO");
            CategoriasMovimientoCaja.Add("PROVEEDOR");
            CategoriasMovimientoCaja.Add("GASTO");
            CategoriasMovimientoCaja.Add("OTRO");
        }

        CategoriaMovimientoCajaSeleccionada = CategoriasMovimientoCaja[0];
    }

    private async Task CargarDatosCajaAvanzadaAsync()
    {
        MensajeCajaAvanzada = string.Empty;
        OnPropertyChanged(nameof(PuedeRegistrarMovimientoCaja));

        await CargarHistorialCajasAsync();

        if (HayCajaAbierta && CajaActual is not null)
        {
            await CargarArqueoActualAsync(CajaActual.Id);
            if (ArqueoCajaActual is not null)
                ArqueoSeleccionado = ArqueoCajaActual;
        }
        else
        {
            ArqueoCajaActual = null;
            MovimientosCajaActual.Clear();
            OnPropertyChanged(nameof(HayArqueoCajaActual));

            if (ArqueoSeleccionado is null && HistorialCajas.Count > 0)
                await CargarArqueoPorIdAsync(HistorialCajas[0].Id);
        }
    }

    private async Task CargarArqueoActualAsync(long cajaId)
    {
        var arqueo = await _api.ObtenerArqueoCajaAsync(cajaId);
        ArqueoCajaActual = arqueo;
        OnPropertyChanged(nameof(HayArqueoCajaActual));

        MovimientosCajaActual.Clear();
        if (arqueo is not null)
        {
            foreach (var m in arqueo.Movimientos)
                MovimientosCajaActual.Add(m);
        }
    }

    private async Task CargarArqueoPorIdAsync(long cajaId)
    {
        ArqueoSeleccionado = await _api.ObtenerArqueoCajaAsync(cajaId);
    }

    [RelayCommand]
    private async Task CargarHistorialCajasAsync()
    {
        var lista = await _api.ObtenerHistorialCajasAsync(40);
        HistorialCajas.Clear();
        foreach (var c in lista)
            HistorialCajas.Add(c);
    }

    [RelayCommand]
    private async Task SeleccionarCajaArqueoAsync(CajaResumenDto? caja)
    {
        if (caja is null) return;
        MensajeCajaAvanzada = string.Empty;
        var arq = await _api.ObtenerArqueoCajaAsync(caja.Id);
        if (arq is null)
        {
            MensajeCajaAvanzada = $"No se pudo cargar el arqueo de la caja #{caja.Id}.";
            return;
        }

        ArqueoSeleccionado = arq;
    }

    [RelayCommand]
    private async Task RefrescarArqueoActualAsync()
    {
        MensajeCajaAvanzada = string.Empty;
        await CargarDatosCajaAvanzadaAsync();
    }

    [RelayCommand]
    private async Task RegistrarMovimientoCajaAsync()
    {
        MensajeCajaAvanzada = string.Empty;

        if (!PuedeRegistrarMovimientoCaja || CajaActual is null)
        {
            MensajeCajaAvanzada = "Necesitás una caja abierta propia (o de administrador) para registrar movimientos.";
            return;
        }

        if (!TryParseDecimal(MontoMovimientoCajaTexto, out var monto) || monto <= 0m)
        {
            MensajeCajaAvanzada = "Ingresá un monto válido mayor a cero.";
            return;
        }

        var descripcion = (DescripcionMovimientoCajaTexto ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(descripcion))
        {
            MensajeCajaAvanzada = "Ingresá una descripción para el movimiento.";
            return;
        }

        var req = new CrearMovimientoCajaRequest(
            Tipo: TipoMovimientoCajaSeleccionado,
            Categoria: CategoriaMovimientoCajaSeleccionada,
            Monto: monto,
            Descripcion: descripcion
        );

        var (ok, id, error) = await _api.RegistrarMovimientoCajaAsync(CajaActual.Id, req);
        if (!ok)
        {
            MensajeCajaAvanzada = $"Error al registrar movimiento: {error}";
            return;
        }

        MontoMovimientoCajaTexto = string.Empty;
        DescripcionMovimientoCajaTexto = string.Empty;

        await CargarArqueoActualAsync(CajaActual.Id);
        if (ArqueoSeleccionado?.CajaId == CajaActual.Id)
            ArqueoSeleccionado = ArqueoCajaActual;

        MensajeCajaAvanzada = $"Movimiento #{id} ({req.Tipo} - {req.Categoria}) registrado por ${req.Monto:N2}.";
    }
}
