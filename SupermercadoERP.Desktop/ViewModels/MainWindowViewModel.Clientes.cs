using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SupermercadoERP.Desktop.Services;

namespace SupermercadoERP.Desktop.ViewModels;

public partial class MainWindowViewModel
{
    public ObservableCollection<ClienteDto> Clientes { get; } = new();
    public ObservableCollection<ClienteDto> ClientesPos { get; } = new();
    public ObservableCollection<MovimientoCuentaCorrienteDto> MovimientosCliente { get; } = new();

    public ObservableCollection<MedioPagoOpcion> MediosPagoCobroCliente { get; } = new()
    {
        new(1, "EFECTIVO"),
        new(2, "DEBITO"),
        new(3, "CREDITO"),
        new(4, "QR"),
        new(5, "TRANSFERENCIA")
    };

    public ObservableCollection<string> TiposAjusteCliente { get; } = new()
    {
        "AJUSTE_DEBITO",
        "AJUSTE_CREDITO"
    };

    [ObservableProperty]
    private bool _mostrarPanelClientes;

    [ObservableProperty]
    private string _busquedaClienteTexto = string.Empty;

    [ObservableProperty]
    private bool _mostrarClientesInactivos;

    [ObservableProperty]
    private string _mensajeClientes = string.Empty;

    [ObservableProperty]
    private int _resumenClientesActivos;

    [ObservableProperty]
    private int _resumenClientesConDeuda;

    [ObservableProperty]
    private decimal _resumenDeudaTotal;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayClienteSeleccionado))]
    private ClienteDto? _clienteSeleccionado;

    public bool HayClienteSeleccionado => ClienteSeleccionado is not null;

    // --- Ficha de alta / edición ---
    [ObservableProperty]
    private long? _clienteEditandoId;

    [ObservableProperty]
    private string _tituloFormCliente = "Nuevo Cliente";

    [ObservableProperty]
    private string _cliNombre = string.Empty;

    [ObservableProperty]
    private string _cliDniCuit = string.Empty;

    [ObservableProperty]
    private string _cliTelefono = string.Empty;

    [ObservableProperty]
    private string _cliEmail = string.Empty;

    [ObservableProperty]
    private string _cliDireccion = string.Empty;

    [ObservableProperty]
    private string _cliLimiteCreditoTexto = "0";

    [ObservableProperty]
    private bool _cliActivo = true;

    public bool PuedeGuardarCliente => EsAdmin || ClienteEditandoId is null;
    public bool MostrandoEdicionCliente => ClienteEditandoId.HasValue;

    // --- Pago de cuenta corriente ---
    [ObservableProperty]
    private string _pagoClienteMontoTexto = string.Empty;

    [ObservableProperty]
    private MedioPagoOpcion? _pagoClienteMedioSeleccionado;

    [ObservableProperty]
    private string _pagoClienteDescripcionTexto = string.Empty;

    // --- Ajuste manual (ADMIN) ---
    [ObservableProperty]
    private string _ajusteClienteTipoSeleccionado = "AJUSTE_DEBITO";

    [ObservableProperty]
    private string _ajusteClienteMontoTexto = string.Empty;

    [ObservableProperty]
    private string _ajusteClienteDescripcionTexto = string.Empty;

    // --- Selección de cliente en el POS ---
    [ObservableProperty]
    private ClienteDto? _clientePosSeleccionado;

    public bool MostrarSelectorClientePos =>
        (MedioPagoSeleccionado is not null && MedioPagoSeleccionado.Id == 6) ||
        PagosCombinados.Any(p => p.MedioPagoId == 6);

    partial void OnClienteEditandoIdChanged(long? value)
    {
        OnPropertyChanged(nameof(PuedeGuardarCliente));
        OnPropertyChanged(nameof(MostrandoEdicionCliente));
    }

    private async Task CargarClientesPosSiNecesarioAsync()
    {
        if (MostrarSelectorClientePos && ClientesPos.Count == 0)
            await RefrescarClientesPosAsync();
    }

    [RelayCommand]
    private async Task RefrescarClientesPosAsync()
    {
        var actualId = ClientePosSeleccionado?.Id;
        var lista = await _api.ObtenerClientesAsync(incluirInactivos: false, buscar: null);
        ClientesPos.Clear();
        foreach (var c in lista)
            ClientesPos.Add(c);

        if (actualId.HasValue)
            ClientePosSeleccionado = ClientesPos.FirstOrDefault(c => c.Id == actualId.Value);
    }

    [RelayCommand]
    private async Task AbrirPanelClientesAsync()
    {
        LimpiarMensaje();
        CerrarTodosLosModales();
        MensajeClientes = string.Empty;
        PagoClienteMedioSeleccionado ??= MediosPagoCobroCliente[0];
        LimpiarFormCliente();

        await CargarResumenClientesAsync();
        await CargarClientesAsync();
        MostrarPanelClientes = true;
    }

    [RelayCommand]
    private void CerrarPanelClientes()
    {
        MostrarPanelClientes = false;
    }

    [RelayCommand]
    private async Task BuscarClientesAsync()
    {
        MensajeClientes = string.Empty;
        await CargarClientesAsync();
    }

    private async Task CargarResumenClientesAsync()
    {
        var r = await _api.ObtenerResumenClientesAsync();
        if (r is null) return;
        ResumenClientesActivos = r.TotalClientesActivos;
        ResumenClientesConDeuda = r.ClientesConDeuda;
        ResumenDeudaTotal = r.DeudaTotal;
    }

    private async Task CargarClientesAsync()
    {
        var seleccionadoId = ClienteSeleccionado?.Id;
        var lista = await _api.ObtenerClientesAsync(MostrarClientesInactivos, BusquedaClienteTexto);

        Clientes.Clear();
        foreach (var c in lista)
            Clientes.Add(c);

        if (seleccionadoId.HasValue)
        {
            ClienteSeleccionado = Clientes.FirstOrDefault(c => c.Id == seleccionadoId.Value);
            if (ClienteSeleccionado is not null)
                await CargarMovimientosClienteAsync(ClienteSeleccionado.Id);
        }
    }

    private async Task CargarMovimientosClienteAsync(long clienteId)
    {
        var movs = await _api.ObtenerMovimientosClienteAsync(clienteId, 100);
        MovimientosCliente.Clear();
        foreach (var m in movs)
            MovimientosCliente.Add(m);
    }

    [RelayCommand]
    private async Task SeleccionarClienteCuentaAsync(ClienteDto? cliente)
    {
        if (cliente is null) return;
        MensajeClientes = string.Empty;
        ClienteSeleccionado = cliente;
        PagoClienteMedioSeleccionado ??= MediosPagoCobroCliente[0];
        PagoClienteMontoTexto = cliente.SaldoActual > 0m
            ? cliente.SaldoActual.ToString("0.##", CultureInfo.InvariantCulture)
            : string.Empty;
        PagoClienteDescripcionTexto = string.Empty;
        await CargarMovimientosClienteAsync(cliente.Id);
    }

    [RelayCommand]
    private void NuevoCliente()
    {
        LimpiarFormCliente();
        MensajeClientes = string.Empty;
    }

    [RelayCommand]
    private void EditarCliente(ClienteDto? cliente)
    {
        if (cliente is null) return;
        MensajeClientes = string.Empty;
        ClienteEditandoId = cliente.Id;
        TituloFormCliente = $"Editando Cliente #{cliente.Id}";
        CliNombre = cliente.Nombre;
        CliDniCuit = cliente.DniCuit ?? string.Empty;
        CliTelefono = cliente.Telefono ?? string.Empty;
        CliEmail = cliente.Email ?? string.Empty;
        CliDireccion = cliente.Direccion ?? string.Empty;
        CliLimiteCreditoTexto = cliente.LimiteCredito.ToString("0.##", CultureInfo.InvariantCulture);
        CliActivo = cliente.Activo;
    }

    private void LimpiarFormCliente()
    {
        ClienteEditandoId = null;
        TituloFormCliente = "Nuevo Cliente";
        CliNombre = string.Empty;
        CliDniCuit = string.Empty;
        CliTelefono = string.Empty;
        CliEmail = string.Empty;
        CliDireccion = string.Empty;
        CliLimiteCreditoTexto = "0";
        CliActivo = true;
    }

    [RelayCommand]
    private async Task GuardarClienteAsync()
    {
        MensajeClientes = string.Empty;

        var nombre = (CliNombre ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(nombre))
        {
            MensajeClientes = "El nombre del cliente es obligatorio.";
            return;
        }

        if (!TryParseDecimal(CliLimiteCreditoTexto, out var limite) || limite < 0m)
        {
            MensajeClientes = "El límite de crédito debe ser un número mayor o igual a 0 (0 = sin límite).";
            return;
        }

        var dni = string.IsNullOrWhiteSpace(CliDniCuit) ? null : CliDniCuit.Trim();
        var tel = string.IsNullOrWhiteSpace(CliTelefono) ? null : CliTelefono.Trim();
        var email = string.IsNullOrWhiteSpace(CliEmail) ? null : CliEmail.Trim();
        var dir = string.IsNullOrWhiteSpace(CliDireccion) ? null : CliDireccion.Trim();

        if (ClienteEditandoId is null)
        {
            var (ok, id, error) = await _api.CrearClienteAsync(
                new CrearClienteRequest(nombre, dni, tel, email, dir, limite));
            if (!ok)
            {
                MensajeClientes = $"Error al crear cliente: {error}";
                return;
            }
            MensajeClientes = $"Cliente #{id} creado correctamente.";
        }
        else
        {
            if (!EsAdmin)
            {
                MensajeClientes = "Solo un ADMIN puede modificar clientes existentes.";
                return;
            }

            var (ok, error) = await _api.ActualizarClienteAsync(
                ClienteEditandoId.Value,
                new ActualizarClienteRequest(nombre, dni, tel, email, dir, limite, CliActivo));
            if (!ok)
            {
                MensajeClientes = $"Error al actualizar cliente: {error}";
                return;
            }
            MensajeClientes = $"Cliente #{ClienteEditandoId} actualizado.";
        }

        LimpiarFormCliente();
        await CargarResumenClientesAsync();
        await CargarClientesAsync();
        await RefrescarClientesPosAsync();
    }

    [RelayCommand]
    private async Task EliminarClienteAsync(ClienteDto? cliente)
    {
        if (cliente is null) return;
        MensajeClientes = string.Empty;

        var (ok, error) = await _api.EliminarClienteAsync(cliente.Id);
        if (!ok)
        {
            MensajeClientes = $"No se pudo dar de baja al cliente: {error}";
            return;
        }

        if (ClienteSeleccionado?.Id == cliente.Id)
        {
            ClienteSeleccionado = null;
            MovimientosCliente.Clear();
        }

        MensajeClientes = $"Cliente '{cliente.Nombre}' dado de baja.";
        await CargarResumenClientesAsync();
        await CargarClientesAsync();
        await RefrescarClientesPosAsync();
    }

    [RelayCommand]
    private async Task RegistrarPagoClienteAsync()
    {
        MensajeClientes = string.Empty;

        if (ClienteSeleccionado is null)
        {
            MensajeClientes = "Seleccioná un cliente de la lista.";
            return;
        }

        if (!TryParseDecimal(PagoClienteMontoTexto, out var monto) || monto <= 0m)
        {
            MensajeClientes = "Ingresá un monto válido mayor a cero.";
            return;
        }

        var medio = PagoClienteMedioSeleccionado ?? MediosPagoCobroCliente[0];
        long? cajaId = (HayCajaAbierta && !CajaPerteneceAOtroUsuario && CajaActual is not null)
            ? CajaActual.Id
            : null;

        var req = new RegistrarPagoClienteRequest(
            Monto: monto,
            MedioPagoId: medio.Id,
            CajaId: cajaId,
            Descripcion: string.IsNullOrWhiteSpace(PagoClienteDescripcionTexto) ? null : PagoClienteDescripcionTexto.Trim()
        );

        var cliId = ClienteSeleccionado.Id;
        var (ok, data, error) = await _api.RegistrarPagoClienteAsync(cliId, req);
        if (!ok || data is null)
        {
            MensajeClientes = $"No se pudo registrar el pago: {error}";
            return;
        }

        PagoClienteMontoTexto = string.Empty;
        PagoClienteDescripcionTexto = string.Empty;
        await CargarResumenClientesAsync();
        await CargarClientesAsync();
        await RefrescarClientesPosAsync();

        var sufijoCaja = (medio.Id == 1 && cajaId.HasValue)
            ? $" (ingresado a Caja #{cajaId.Value})"
            : string.Empty;
        MensajeClientes = $"Pago #{data.MovimientoId} registrado por ${monto:N2} ({medio.Nombre}){sufijoCaja}. Nuevo saldo: ${data.SaldoPosterior:N2}.";
    }

    [RelayCommand]
    private async Task AjustarSaldoClienteAsync()
    {
        MensajeClientes = string.Empty;

        if (!EsAdmin)
        {
            MensajeClientes = "Solo un ADMIN puede realizar ajustes manuales de saldo.";
            return;
        }

        if (ClienteSeleccionado is null)
        {
            MensajeClientes = "Seleccioná un cliente de la lista.";
            return;
        }

        if (!TryParseDecimal(AjusteClienteMontoTexto, out var monto) || monto <= 0m)
        {
            MensajeClientes = "Ingresá un monto de ajuste válido mayor a cero.";
            return;
        }

        var desc = (AjusteClienteDescripcionTexto ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(desc))
        {
            MensajeClientes = "Ingresá el motivo/descripción del ajuste.";
            return;
        }

        var cliId = ClienteSeleccionado.Id;
        var (ok, data, error) = await _api.AjustarSaldoClienteAsync(
            cliId,
            new AjustarSaldoClienteRequest(AjusteClienteTipoSeleccionado, monto, desc));
        if (!ok || data is null)
        {
            MensajeClientes = $"No se pudo ajustar el saldo: {error}";
            return;
        }

        AjusteClienteMontoTexto = string.Empty;
        AjusteClienteDescripcionTexto = string.Empty;
        await CargarResumenClientesAsync();
        await CargarClientesAsync();
        await RefrescarClientesPosAsync();
        MensajeClientes = $"Ajuste #{data.MovimientoId} aplicado. Nuevo saldo: ${data.SaldoPosterior:N2}.";
    }
}
