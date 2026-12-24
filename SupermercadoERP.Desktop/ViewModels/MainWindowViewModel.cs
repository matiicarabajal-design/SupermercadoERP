using Avalonia;
using Avalonia.Styling;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SupermercadoERP.Desktop.Services;

namespace SupermercadoERP.Desktop.ViewModels;

public record MedioPagoOpcion(short Id, string Nombre);
public record PagoPosItem(short MedioPagoId, string MedioPagoNombre, decimal Monto);
public record CompraItemPos(long ProductoId, string Descripcion, decimal Cantidad, decimal CostoUnitario)
{
    public decimal Subtotal => Cantidad * CostoUnitario;
}

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly TerminalConfig _terminal;
    private Guid? _ventaIdempotencyKey;
    private readonly ApiService _api;

    // --- Estado general ---
    [ObservableProperty]
    private bool _estaAutenticado;

    [ObservableProperty]
    private bool _esAdmin;

    [ObservableProperty]
    private string _usuarioLogueado = string.Empty;

    [ObservableProperty]
    private string _mensajeEstado = string.Empty;

    [ObservableProperty]
    private bool _esError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoTema))]
    private bool _esModoOscuro;

    public string TextoTema => EsModoOscuro ? "☀ Modo Claro" : "☾ Modo Oscuro";

    // --- Login ---
    [ObservableProperty]
    private string _username = "admin";

    [ObservableProperty]
    private string _password = string.Empty;

    // --- POS ---
    [ObservableProperty]
    private string _codigoBarrasInput = string.Empty;

    public ObservableCollection<ProductoDto> SugerenciasPos { get; } = new();

    [ObservableProperty]
    private bool _mostrarSugerenciasPos;

    public ObservableCollection<CartItemViewModel> Carrito { get; } = new();

    public ObservableCollection<MedioPagoOpcion> MediosPago { get; } = new()
    {
        new(1, "EFECTIVO"),
        new(2, "DEBITO"),
        new(3, "CREDITO"),
        new(4, "QR"),
        new(5, "TRANSFERENCIA"),
        new(6, "CUENTA CORRIENTE")
    };

    [ObservableProperty]
    private MedioPagoOpcion _medioPagoSeleccionado;

    [ObservableProperty]
    private decimal _subtotalVenta;

    [ObservableProperty]
    private string _descuentoTexto = "0";

    [ObservableProperty]
    private decimal _totalVenta;

    public ObservableCollection<PagoPosItem> PagosCombinados { get; } = new();

    [ObservableProperty]
    private string _montoPagoTexto = string.Empty;

    public decimal TotalPagado => PagosCombinados.Sum(p => p.Monto);
    public decimal RestantePorPagar => Math.Max(0, TotalVenta - TotalPagado);
    public bool HayPagosCombinados => PagosCombinados.Count > 0;

    [ObservableProperty]
    private long? _ultimaVentaId;

    // --- Efectivo / Vuelto ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vuelto))]
    private string _montoRecibidoTexto = string.Empty;

    public bool EsEfectivo => MedioPagoSeleccionado?.Nombre == "EFECTIVO";

    public decimal Vuelto
    {
        get
        {
            if (!EsEfectivo) return 0;
            if (!TryParseDecimal(MontoRecibidoTexto, out var recibido))
                return 0;

            return Math.Max(0, recibido - TotalVenta);
        }
    }

    // --- Gestión de Caja ---
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayCajaAbierta))]
    [NotifyPropertyChangedFor(nameof(EstadoCajaTexto))]
    [NotifyPropertyChangedFor(nameof(BotonCajaTexto))]
    private CajaDto? _cajaActual;

    public bool HayCajaAbierta => CajaActual is not null && string.Equals(CajaActual.Estado, "ABIERTA", StringComparison.OrdinalIgnoreCase);
    public bool CajaPerteneceAOtroUsuario => HayCajaAbierta && _api.UsuarioId > 0 && CajaActual!.UsuarioId != _api.UsuarioId;
    public string EstadoCajaTexto => !HayCajaAbierta
        ? $"{_terminal.Nombre} · CERRADA"
        : CajaPerteneceAOtroUsuario
            ? $"{_terminal.Nombre} · OTRO TURNO (#{CajaActual!.UsuarioId})"
            : $"{_terminal.Nombre} · ABIERTA (#{CajaActual!.Id})";
    public string BotonCajaTexto => HayCajaAbierta ? "Cerrar Caja" : "Abrir Caja";

    [ObservableProperty]
    private bool _mostrarPanelCaja;

    [ObservableProperty]
    private string _montoInicialCajaTexto = "0";

    [ObservableProperty]
    private string _montoCierreCajaTexto = string.Empty;

    [ObservableProperty]
    private string _resumenCierreTexto = string.Empty;

    // --- Gestión de Usuarios ---
    [ObservableProperty]
    private bool _mostrarPanelUsuarios;

    public ObservableCollection<UsuarioResumenDto> Usuarios { get; } = new();

    public ObservableCollection<string> RolesDisponibles { get; } = new() { "CAJERO", "ADMIN" };

    [ObservableProperty]
    private long? _usuarioEditandoId;

    [ObservableProperty]
    private string _usrUsername = string.Empty;

    [ObservableProperty]
    private string _usrPassword = string.Empty;

    [ObservableProperty]
    private string _usrRolSeleccionado = "CAJERO";

    [ObservableProperty]
    private bool _usrActivo = true;

    [ObservableProperty]
    private string _tituloFormUsuario = "Nuevo Usuario";

    [ObservableProperty]
    private string _mensajeUsuario = string.Empty;

    // --- Gestión de Categorías ---
    [ObservableProperty]
    private bool _mostrarPanelCategorias;

    public ObservableCollection<CategoriaDto> Categorias { get; } = new();

    [ObservableProperty]
    private long? _categoriaEditandoId;

    [ObservableProperty]
    private string _catNombre = string.Empty;

    [ObservableProperty]
    private string _tituloFormCategoria = "Nueva Categoría";

    [ObservableProperty]
    private string _mensajeCategoria = string.Empty;

    // --- Gestión de Productos ---
    [ObservableProperty]
    private bool _mostrarPanelProductos;

    public ObservableCollection<ProductoDto> Productos { get; } = new();

    [ObservableProperty]
    private long? _productoEditandoId;

    [ObservableProperty]
    private string _prodCodigoBarras = string.Empty;

    [ObservableProperty]
    private string _prodDescripcion = string.Empty;

    [ObservableProperty]
    private string _prodUnidadMedida = "UN";

    [ObservableProperty]
    private string _prodPrecioVentaTexto = string.Empty;

    [ObservableProperty]
    private CategoriaDto? _prodCategoriaSeleccionada;

    [ObservableProperty]
    private string _tituloFormProducto = "Nuevo Producto";

    [ObservableProperty]
    private string _mensajeProducto = string.Empty;

    // --- Gestión de Stock ---
    [ObservableProperty]
    private bool _mostrarPanelStock;

    [ObservableProperty]
    private ProductoDto? _stockProductoSeleccionado;

    [ObservableProperty]
    private string _stockActualTexto = "Seleccioná un producto";

    public ObservableCollection<MovimientoStockDto> MovimientosStock { get; } = new();

    public ObservableCollection<string> TiposMovimientoStock { get; } = new()
    {
        "COMPRA",
        "AJUSTE",
        "MERMA",
        "DEVOLUCION"
    };

    [ObservableProperty]
    private string _stockTipoSeleccionado = "COMPRA";

    [ObservableProperty]
    private string _stockCantidadTexto = string.Empty;

    [ObservableProperty]
    private string _stockMotivoTexto = string.Empty;

    [ObservableProperty]
    private string _mensajeStock = string.Empty;

    // --- Historial de Ventas ---
    [ObservableProperty]
    private bool _mostrarPanelVentas;

    public ObservableCollection<VentaResumenDto> VentasRecientes { get; } = new();

    [ObservableProperty]
    private VentaDetalleDto? _ventaSeleccionadaDetalle;

    [ObservableProperty]
    private string _mensajeVentas = string.Empty;

    // --- Reportes ---
    [ObservableProperty]
    private bool _mostrarPanelReportes;

    [ObservableProperty]
    private string _fechaReporteTexto = DateTime.Now.ToString("yyyy-MM-dd");

    [ObservableProperty]
    private ResumenVentasDiarioDto? _resumenDiario;

    public ObservableCollection<StockBajoDto> StockBajo { get; } = new();

    [ObservableProperty]
    private string _mensajeReportes = string.Empty;

    // --- Proveedores y Compras ---
    [ObservableProperty]
    private bool _mostrarPanelCompras;

    public ObservableCollection<ProveedorDto> Proveedores { get; } = new();
    public ObservableCollection<CompraResumenDto> ComprasRecientes { get; } = new();
    public ObservableCollection<CompraItemPos> ItemsCompra { get; } = new();

    [ObservableProperty]
    private ProveedorDto? _compraProveedorSeleccionado;

    [ObservableProperty]
    private string _compraNumeroComprobante = string.Empty;

    [ObservableProperty]
    private ProductoDto? _compraProductoSeleccionado;

    [ObservableProperty]
    private string _compraCantidadTexto = "1";

    [ObservableProperty]
    private string _compraCostoTexto = string.Empty;

    [ObservableProperty]
    private decimal _totalCompra;

    [ObservableProperty]
    private string _mensajeCompras = string.Empty;

    [ObservableProperty]
    private long? _proveedorEditandoId;

    [ObservableProperty]
    private string _provRazonSocial = string.Empty;

    [ObservableProperty]
    private string _provCuit = string.Empty;

    [ObservableProperty]
    private string _provTelefono = string.Empty;

    [ObservableProperty]
    private string _provEmail = string.Empty;

    [ObservableProperty]
    private string _tituloFormProveedor = "Nuevo Proveedor";

    [ObservableProperty]
    private string _mensajeProveedor = string.Empty;

    public MainWindowViewModel()
    {
        _terminal = TerminalConfigService.CargarOCrear();
        _api = new ApiService(_terminal.ApiUrl);
        _ = VerificarSetupInicialAsync();
        _medioPagoSeleccionado = MediosPago[0];
        Carrito.CollectionChanged += (_, e) =>
        {
            if (e.NewItems is not null)
                foreach (CartItemViewModel it in e.NewItems)
                    it.OnChanged = RecalcularTotal;
            if (e.OldItems is not null)
                foreach (CartItemViewModel it in e.OldItems)
                    it.OnChanged = null;
            RecalcularTotal();
        };
        PagosCombinados.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(TotalPagado));
            OnPropertyChanged(nameof(RestantePorPagar));
            OnPropertyChanged(nameof(HayPagosCombinados));
            OnPropertyChanged(nameof(MostrarSelectorClientePos));
            _ = CargarClientesPosSiNecesarioAsync();
        };
    }

    partial void OnDescuentoTextoChanged(string value)
    {
        RecalcularTotal();
    }

    partial void OnCodigoBarrasInputChanged(string value)
    {
        ActualizarSugerenciasPos(value);
    }

    private void ActualizarSugerenciasPos(string texto)
    {
        SugerenciasPos.Clear();
        Clientes.Clear();
        ClientesPos.Clear();
        MovimientosCliente.Clear();
        ClienteSeleccionado = null;
        ClientePosSeleccionado = null;
        var q = (texto ?? string.Empty).Trim();
        if (q.Length < 2)
        {
            MostrarSugerenciasPos = false;
            return;
        }

        var coincidencias = Productos
            .Where(p => p.Activo &&
                        (p.Descripcion.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                         (!string.IsNullOrWhiteSpace(p.CodigoBarras) &&
                          p.CodigoBarras.Contains(q, StringComparison.OrdinalIgnoreCase))))
            .Take(6);

        foreach (var prod in coincidencias)
            SugerenciasPos.Add(prod);

        MostrarSugerenciasPos = SugerenciasPos.Count > 0;
    }

    partial void OnMedioPagoSeleccionadoChanged(MedioPagoOpcion value)
    {
        OnPropertyChanged(nameof(MostrarSelectorClientePos));
        _ = CargarClientesPosSiNecesarioAsync();
        OnPropertyChanged(nameof(EsEfectivo));
        OnPropertyChanged(nameof(Vuelto));
    }

    partial void OnStockProductoSeleccionadoChanged(ProductoDto? value)
    {
        _ = CargarStockProductoAsync(value);
    }

    [RelayCommand]
    private void AlternarTema()
    {
        EsModoOscuro = !EsModoOscuro;
        if (Application.Current is not null)
        {
            Application.Current.RequestedThemeVariant = EsModoOscuro
                ? ThemeVariant.Dark
                : ThemeVariant.Light;
        }
    }

    [RelayCommand]
    private void CerrarModales()
    {
        CerrarTodosLosModales();
    }

    private void CerrarTodosLosModales()
    {
        MostrarPanelCaja = false;
        MostrarPanelUsuarios = false;
        MostrarPanelCategorias = false;
        MostrarPanelProductos = false;
        MostrarPanelStock = false;
        MostrarPanelVentas = false;
        MostrarPanelReportes = false;
        MostrarPanelCompras = false;
        MostrarPanelClientes = false;
    }

    [RelayCommand]
    private async Task IniciarSesionAsync()
    {
        LimpiarMensaje();
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Password))
        {
            MostrarError("Ingresá usuario y contraseña.");
            return;
        }

        var res = await _api.LoginAsync(Username.Trim(), Password);
        if (res is null)
        {
            MostrarError("Credenciales inválidas o API sin conexión.");
            return;
        }

        UsuarioLogueado = $"{res.Username} ({res.Rol})";
        EsAdmin = string.Equals(res.Rol, "ADMIN", StringComparison.OrdinalIgnoreCase);
        EstaAutenticado = true;
        Password = string.Empty;

        await ActualizarEstadoCajaAsync();
        await CargarProductosAsync();

        if (CajaPerteneceAOtroUsuario)
        {
            MostrarError($"Atención: {_terminal.Nombre} tiene un turno abierto por el usuario #{CajaActual!.UsuarioId}. Debe cerrarse antes de cobrar.");
        }
        else
        {
            MostrarOk(HayCajaAbierta
                ? $"Sesión iniciada en {_terminal.Nombre}. Turno #{CajaActual!.Id} abierto."
                : $"Sesión iniciada en {_terminal.Nombre}. Caja cerrada.");
        }
    }

    [RelayCommand]
    private void CerrarSesion()
    {
        EstaAutenticado = false;
        EsAdmin = false;
        CerrarTodosLosModales();
        _ventaIdempotencyKey = null;
        Carrito.Clear();
        PagosCombinados.Clear();
        TipoDescuentoSeleccionado = "$";
        DescuentoTexto = "0";
        MontoPagoTexto = string.Empty;
        SugerenciasPos.Clear();
        MostrarSugerenciasPos = false;
        Usuarios.Clear();
        Categorias.Clear();
        Productos.Clear();
        MovimientosStock.Clear();
        VentasRecientes.Clear();
        StockBajo.Clear();
        Proveedores.Clear();
        ComprasRecientes.Clear();
        ItemsCompra.Clear();
        ResumenDiario = null;
        VentaSeleccionadaDetalle = null;
        UltimaVentaId = null;
        StockProductoSeleccionado = null;
        ProdCategoriaSeleccionada = null;
        CodigoBarrasInput = string.Empty;
        MontoRecibidoTexto = string.Empty;
        UsuarioLogueado = string.Empty;
        CajaActual = null;
        ResumenCierreTexto = string.Empty;
        LimpiarMensaje();
    }

    // --- Comandos de Usuarios ---
    [RelayCommand]
    private async Task AbrirPanelUsuariosAsync()
    {
        LimpiarMensaje();
        CerrarTodosLosModales();
        MensajeUsuario = string.Empty;
        LimpiarFormUsuario();
        await CargarUsuariosAsync();
        MostrarPanelUsuarios = true;
    }

    [RelayCommand]
    private void CerrarPanelUsuarios()
    {
        MostrarPanelUsuarios = false;
    }

    private async Task CargarUsuariosAsync()
    {
        var lista = await _api.ObtenerUsuariosAsync();
        Usuarios.Clear();
        foreach (var u in lista)
            Usuarios.Add(u);
    }

    [RelayCommand]
    private void NuevoUsuario()
    {
        LimpiarFormUsuario();
        MensajeUsuario = string.Empty;
    }

    [RelayCommand]
    private void EditarUsuario(UsuarioResumenDto? usr)
    {
        if (usr is null) return;
        UsuarioEditandoId = usr.Id;
        TituloFormUsuario = $"Editando Usuario #{usr.Id}";
        UsrUsername = usr.Username;
        UsrPassword = string.Empty;
        UsrRolSeleccionado = usr.Rol.ToUpperInvariant();
        UsrActivo = usr.Activo;
        MensajeUsuario = string.Empty;
    }

    [RelayCommand]
    private async Task GuardarUsuarioAsync()
    {
        MensajeUsuario = string.Empty;

        if (UsuarioEditandoId is null)
        {
            if (string.IsNullOrWhiteSpace(UsrUsername) || string.IsNullOrWhiteSpace(UsrPassword) || UsrPassword.Length < 4)
            {
                MensajeUsuario = "Username obligatorio y contraseña de al menos 4 caracteres.";
                return;
            }

            var (ok, id, error) = await _api.CrearUsuarioAsync(
                new CrearUsuarioRequest(UsrUsername.Trim(), UsrPassword, UsrRolSeleccionado));

            if (!ok)
            {
                MensajeUsuario = $"Error al crear usuario: {error}";
                return;
            }

            await CargarUsuariosAsync();
            LimpiarFormUsuario();
            MensajeUsuario = $"Usuario #{id} creado correctamente.";
        }
        else
        {
            var id = UsuarioEditandoId.Value;
            var (ok, error) = await _api.ActualizarUsuarioAsync(
                id, new ActualizarUsuarioRequest(UsrRolSeleccionado, UsrActivo));

            if (!ok)
            {
                MensajeUsuario = $"Error al actualizar usuario: {error}";
                return;
            }

            if (!string.IsNullOrWhiteSpace(UsrPassword))
            {
                var (okPwd, errPwd) = await _api.CambiarPasswordUsuarioAsync(id, UsrPassword);
                if (!okPwd)
                {
                    MensajeUsuario = $"Usuario actualizado, pero error al cambiar contraseña: {errPwd}";
                    await CargarUsuariosAsync();
                    return;
                }
            }

            await CargarUsuariosAsync();
            LimpiarFormUsuario();
            MensajeUsuario = $"Usuario #{id} actualizado correctamente.";
        }
    }

    private void LimpiarFormUsuario()
    {
        UsuarioEditandoId = null;
        TituloFormUsuario = "Nuevo Usuario";
        UsrUsername = string.Empty;
        UsrPassword = string.Empty;
        UsrRolSeleccionado = "CAJERO";
        UsrActivo = true;
    }

    // --- Comandos de Caja ---
    private async Task ActualizarEstadoCajaAsync()
    {
        CajaActual = await _api.ObtenerCajaAbiertaAsync(sucursalId: _terminal.SucursalId, numeroCaja: _terminal.NumeroCaja);
    }

    [RelayCommand]
    private async Task AlternarPanelCajaAsync()
    {
        LimpiarMensaje();
        var abrir = !MostrarPanelCaja;
        CerrarTodosLosModales();
        ResumenCierreTexto = string.Empty;
        await ActualizarEstadoCajaAsync();
        if (abrir)
            await CargarDatosCajaAvanzadaAsync();
        MostrarPanelCaja = abrir;
    }

    [RelayCommand]
    private void CerrarPanelCaja()
    {
        MostrarPanelCaja = false;
    }

    [RelayCommand]
    private async Task ConfirmarAbrirCajaAsync()
    {
        LimpiarMensaje();
        if (!TryParseDecimal(MontoInicialCajaTexto, out var montoInicial) || montoInicial < 0)
        {
            MostrarError("Ingresá un monto inicial válido (>= 0).");
            return;
        }

        var (ok, cajaId, error) = await _api.AbrirCajaAsync(
            new AbrirCajaRequest(SucursalId: _terminal.SucursalId, NumeroCaja: _terminal.NumeroCaja, UsuarioId: _api.UsuarioId, MontoInicial: montoInicial));

        if (!ok || cajaId is null)
        {
            MostrarError($"No se pudo abrir la caja: {error}");
            return;
        }

        await ActualizarEstadoCajaAsync();
        await CargarDatosCajaAvanzadaAsync();
        MontoInicialCajaTexto = "0";
        MostrarPanelCaja = false;
        MostrarOk($"Caja #{cajaId} abierta con monto inicial ${montoInicial:N2}.");
    }

    [RelayCommand]
    private async Task ConfirmarCerrarCajaAsync()
    {
        LimpiarMensaje();
        if (CajaActual is null)
        {
            MostrarError("No hay una caja abierta para cerrar.");
            return;
        }

        if (!TryParseDecimal(MontoCierreCajaTexto, out var montoCierre) || montoCierre < 0)
        {
            MostrarError("Ingresá un efectivo contado válido (>= 0).");
            return;
        }

        var cajaId = CajaActual.Id;
        var (ok, data, error) = await _api.CerrarCajaAsync(cajaId, new CerrarCajaRequest(montoCierre));
        if (!ok || data is null)
        {
            MostrarError($"No se pudo cerrar la caja: {error}");
            return;
        }

        ResumenCierreTexto = $"Caja #{cajaId} cerrada — Inicial: ${data.MontoInicial:N2} | Ventas efvo: ${data.VentasEfectivo:N2} | Devol.: -${data.DevolucionesEfectivo:N2} | Cta.Cte.: +${data.CobrosCuentaCorrienteEfectivo:N2} | Ing.: +${data.IngresosManuales:N2} | Egr.: -${data.EgresosManuales:N2} | Esperado: ${data.MontoEsperado:N2} | Contado: ${data.MontoCierre:N2} | Dif.: ${data.Diferencia:N2}";
        CajaActual = null;
        MontoCierreCajaTexto = string.Empty;
        await CargarArqueoPorIdAsync(cajaId);
        await CargarDatosCajaAvanzadaAsync();
        MostrarOk(ResumenCierreTexto);
    }

    // --- Comandos de Categorías ---
    private async Task CargarCategoriasAsync()
    {
        var lista = await _api.ObtenerCategoriasAsync();
        Categorias.Clear();
        foreach (var c in lista)
            Categorias.Add(c);
    }

    [RelayCommand]
    private async Task AbrirPanelCategoriasAsync()
    {
        LimpiarMensaje();
        CerrarTodosLosModales();
        MensajeCategoria = string.Empty;
        LimpiarFormCategoria();
        await CargarCategoriasAsync();
        MostrarPanelCategorias = true;
    }

    [RelayCommand]
    private void CerrarPanelCategorias()
    {
        MostrarPanelCategorias = false;
    }

    [RelayCommand]
    private void NuevaCategoria()
    {
        LimpiarFormCategoria();
        MensajeCategoria = string.Empty;
    }

    [RelayCommand]
    private void EditarCategoria(CategoriaDto? cat)
    {
        if (cat is null) return;
        CategoriaEditandoId = cat.Id;
        TituloFormCategoria = $"Editando Categoría #{cat.Id}";
        CatNombre = cat.Nombre;
        MensajeCategoria = string.Empty;
    }

    [RelayCommand]
    private async Task GuardarCategoriaAsync()
    {
        MensajeCategoria = string.Empty;
        if (string.IsNullOrWhiteSpace(CatNombre))
        {
            MensajeCategoria = "El nombre de la categoría es obligatorio.";
            return;
        }

        if (CategoriaEditandoId is null)
        {
            var (ok, id, error) = await _api.CrearCategoriaAsync(new CrearCategoriaRequest(CatNombre.Trim()));
            if (!ok)
            {
                MensajeCategoria = $"Error al crear: {error}";
                return;
            }

            await CargarCategoriasAsync();
            LimpiarFormCategoria();
            MensajeCategoria = $"Categoría #{id} creada correctamente.";
        }
        else
        {
            var id = CategoriaEditandoId.Value;
            var (ok, error) = await _api.ActualizarCategoriaAsync(id, new ActualizarCategoriaRequest(CatNombre.Trim(), Activo: true));
            if (!ok)
            {
                MensajeCategoria = $"Error al actualizar: {error}";
                return;
            }

            await CargarCategoriasAsync();
            LimpiarFormCategoria();
            MensajeCategoria = $"Categoría #{id} actualizada correctamente.";
        }
    }

    [RelayCommand]
    private async Task EliminarCategoriaAsync(CategoriaDto? cat)
    {
        if (cat is null) return;
        MensajeCategoria = string.Empty;

        var (ok, error) = await _api.EliminarCategoriaAsync(cat.Id);
        if (!ok)
        {
            MensajeCategoria = $"Error al eliminar: {error}";
            return;
        }

        await CargarCategoriasAsync();
        if (CategoriaEditandoId == cat.Id)
            LimpiarFormCategoria();
        MensajeCategoria = $"Categoría #{cat.Id} eliminada.";
    }

    private void LimpiarFormCategoria()
    {
        CategoriaEditandoId = null;
        TituloFormCategoria = "Nueva Categoría";
        CatNombre = string.Empty;
    }

    // --- Comandos de Productos ---
    [RelayCommand]
    private async Task AbrirPanelProductosAsync()
    {
        LimpiarMensaje();
        CerrarTodosLosModales();
        MensajeProducto = string.Empty;
        await CargarCategoriasAsync();
        await CargarProductosAsync();
        await CargarDatosAjustePreciosAsync();
        LimpiarFormProducto();
        MostrarPanelProductos = true;
    }

    [RelayCommand]
    private void CerrarPanelProductos()
    {
        MostrarPanelProductos = false;
    }

    private async Task CargarProductosAsync()
    {
        var lista = await _api.ObtenerProductosAsync();
        Productos.Clear();
        foreach (var p in lista)
            Productos.Add(p);
    }

    [RelayCommand]
    private void NuevoProducto()
    {
        LimpiarFormProducto();
        MensajeProducto = string.Empty;
    }

    [RelayCommand]
    private void EditarProducto(ProductoDto? prod)
    {
        if (prod is null) return;
        ProductoEditandoId = prod.Id;
        TituloFormProducto = $"Editando Producto #{prod.Id}";
        ProdCodigoBarras = prod.CodigoBarras ?? string.Empty;
        ProdDescripcion = prod.Descripcion;
        ProdUnidadMedida = string.IsNullOrWhiteSpace(prod.UnidadMedida) ? "UN" : prod.UnidadMedida;
        ProdPrecioVentaTexto = prod.PrecioVenta.ToString("0.##", CultureInfo.InvariantCulture);
        ProdStockMinimoTexto = prod.StockMinimo.ToString("0.##", CultureInfo.InvariantCulture);
        ProdCategoriaSeleccionada = Categorias.FirstOrDefault(c => c.Id == prod.CategoriaId) ?? Categorias.FirstOrDefault();
        MensajeProducto = string.Empty;
    }

    [RelayCommand]
    private async Task GuardarProductoAsync()
    {
        MensajeProducto = string.Empty;
        if (string.IsNullOrWhiteSpace(ProdCodigoBarras) || string.IsNullOrWhiteSpace(ProdDescripcion))
        {
            MensajeProducto = "Código de barras y descripción son obligatorios.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ProdUnidadMedida))
        {
            MensajeProducto = "La unidad de medida es obligatoria (ej: UN, KG, LT).";
            return;
        }

        if (!TryParseDecimal(ProdPrecioVentaTexto, out var precioVenta) || precioVenta <= 0)
        {
            MensajeProducto = "El precio de venta debe ser mayor a cero.";
            return;
        }

        if (ProdCategoriaSeleccionada is null)
        {
            MensajeProducto = "Seleccioná una categoría.";
            return;
        }

        decimal stockMinimo = 0m;
        if (!string.IsNullOrWhiteSpace(ProdStockMinimoTexto) &&
            (!TryParseDecimal(ProdStockMinimoTexto, out stockMinimo) || stockMinimo < 0m))
        {
            MensajeProducto = "El stock mínimo debe ser un número mayor o igual a 0.";
            return;
        }

        var categoriaId = ProdCategoriaSeleccionada.Id;

        if (ProductoEditandoId is null)
        {
            var req = new CrearProductoRequest(
                CategoriaId: categoriaId,
                CodigoBarras: ProdCodigoBarras.Trim(),
                Descripcion: ProdDescripcion.Trim(),
                UnidadMedida: ProdUnidadMedida.Trim(),
                PrecioVenta: precioVenta,
                StockMinimo: stockMinimo);

            var (ok, id, error) = await _api.CrearProductoAsync(req);
            if (!ok)
            {
                MensajeProducto = $"Error al crear: {error}";
                return;
            }

            await CargarProductosAsync();
            await ActualizarContadorStockBajoAsync();
            LimpiarFormProducto();
            MensajeProducto = $"Producto #{id} creado correctamente.";
        }
        else
        {
            var id = ProductoEditandoId.Value;
            var req = new ActualizarProductoRequest(
                CategoriaId: categoriaId,
                CodigoBarras: ProdCodigoBarras.Trim(),
                Descripcion: ProdDescripcion.Trim(),
                UnidadMedida: ProdUnidadMedida.Trim(),
                PrecioVenta: precioVenta,
                Activo: true,
                StockMinimo: stockMinimo);

            var (ok, error) = await _api.ActualizarProductoAsync(id, req);
            if (!ok)
            {
                MensajeProducto = $"Error al actualizar: {error}";
                return;
            }

            await CargarProductosAsync();
            await ActualizarContadorStockBajoAsync();
            LimpiarFormProducto();
            MensajeProducto = $"Producto #{id} actualizado correctamente.";
        }
    }

    [RelayCommand]
    private async Task EliminarProductoAsync(ProductoDto? prod)
    {
        if (prod is null) return;
        MensajeProducto = string.Empty;

        var (ok, error) = await _api.EliminarProductoAsync(prod.Id);
        if (!ok)
        {
            MensajeProducto = $"Error al eliminar: {error}";
            return;
        }

        await CargarProductosAsync();
        if (ProductoEditandoId == prod.Id)
            LimpiarFormProducto();
        MensajeProducto = $"Producto #{prod.Id} eliminado.";
    }

    private void LimpiarFormProducto()
    {
        ProductoEditandoId = null;
        TituloFormProducto = "Nuevo Producto";
        ProdCodigoBarras = string.Empty;
        ProdDescripcion = string.Empty;
        ProdStockMinimoTexto = "0";
        ProdUnidadMedida = "UN";
        ProdPrecioVentaTexto = string.Empty;
        ProdCategoriaSeleccionada = Categorias.FirstOrDefault();
    }

    // --- Comandos de Stock ---
    [RelayCommand]
    private async Task AbrirPanelStockAsync()
    {
        LimpiarMensaje();
        CerrarTodosLosModales();
        MensajeStock = string.Empty;
        StockCantidadTexto = string.Empty;
        StockMotivoTexto = string.Empty;
        await CargarProductosAsync();
        StockProductoSeleccionado = Productos.FirstOrDefault();
        MostrarPanelStock = true;
    }

    [RelayCommand]
    private void CerrarPanelStock()
    {
        MostrarPanelStock = false;
    }

    private async Task CargarStockProductoAsync(ProductoDto? prod)
    {
        MovimientosStock.Clear();
        if (prod is null)
        {
            StockActualTexto = "Seleccioná un producto";
            return;
        }

        var stock = await _api.ObtenerStockAsync(sucursalId: 1, prod.Id);
        var minActual = stock?.StockMinimo ?? prod.StockMinimo;
        StockMinimoEditTexto = minActual.ToString("0.##", CultureInfo.InvariantCulture);
        StockActualTexto = stock is null
            ? $"Actual: 0  |  Mínimo: {minActual:0.###}"
            : $"Actual: {stock.Cantidad:0.###}  |  Mínimo: {minActual:0.###}";

        var movs = await _api.ObtenerMovimientosStockAsync(prod.Id);
        foreach (var m in movs)
            MovimientosStock.Add(m);
    }

    [RelayCommand]
    private async Task RegistrarMovimientoStockAsync()
    {
        MensajeStock = string.Empty;
        if (StockProductoSeleccionado is null)
        {
            MensajeStock = "Seleccioná un producto primero.";
            return;
        }

        if (!TryParseDecimal(StockCantidadTexto, out var cantidad) || cantidad == 0)
        {
            MensajeStock = "Ingresá una cantidad distinta de cero (usá negativo para restar si corresponde).";
            return;
        }

        var req = new RegistrarMovimientoStockRequest(
            SucursalId: 1,
            ProductoId: StockProductoSeleccionado.Id,
            UsuarioId: _api.UsuarioId,
            Tipo: StockTipoSeleccionado,
            Cantidad: cantidad,
            ReferenciaId: null,
            Motivo: string.IsNullOrWhiteSpace(StockMotivoTexto) ? null : StockMotivoTexto.Trim()
        );

        var (ok, id, error) = await _api.RegistrarMovimientoStockAsync(req);
        if (!ok)
        {
            MensajeStock = $"Error al registrar movimiento: {error}";
            return;
        }

        StockCantidadTexto = string.Empty;
        StockMotivoTexto = string.Empty;
        await CargarStockProductoAsync(StockProductoSeleccionado);
        MensajeStock = $"Movimiento #{id} registrado correctamente.";
    }

    // --- Comandos de Compras y Proveedores ---
    [RelayCommand]
    private async Task AbrirPanelComprasAsync()
    {
        LimpiarMensaje();
        CerrarTodosLosModales();
        MensajeCompras = string.Empty;
        MensajeProveedor = string.Empty;
        ItemsCompra.Clear();
        TotalCompra = 0;
        CompraNumeroComprobante = string.Empty;
        CompraCantidadTexto = "1";
        CompraCostoTexto = string.Empty;
        LimpiarFormProveedor();

        await CargarProductosAsync();
        await CargarProveedoresAsync();
        await CargarComprasRecientesAsync();

        CompraProveedorSeleccionado = Proveedores.FirstOrDefault();
        CompraProductoSeleccionado = Productos.FirstOrDefault();
        MostrarPanelCompras = true;
    }

    [RelayCommand]
    private void CerrarPanelCompras()
    {
        MostrarPanelCompras = false;
    }

    private async Task CargarProveedoresAsync()
    {
        var lista = await _api.ObtenerProveedoresAsync();
        Proveedores.Clear();
        foreach (var p in lista)
            Proveedores.Add(p);
    }

    private async Task CargarComprasRecientesAsync()
    {
        var lista = await _api.ObtenerComprasRecientesAsync(50);
        ComprasRecientes.Clear();
        foreach (var c in lista)
            ComprasRecientes.Add(c);
    }

    [RelayCommand]
    private void AgregarItemCompra()
    {
        MensajeCompras = string.Empty;
        if (CompraProductoSeleccionado is null)
        {
            MensajeCompras = "Seleccioná un producto.";
            return;
        }

        if (!TryParseDecimal(CompraCantidadTexto, out var cant) || cant <= 0)
        {
            MensajeCompras = "Ingresá una cantidad mayor a cero.";
            return;
        }

        if (!TryParseDecimal(CompraCostoTexto, out var costo) || costo < 0)
        {
            MensajeCompras = "Ingresá un costo unitario válido (>= 0).";
            return;
        }

        ItemsCompra.Add(new CompraItemPos(
            CompraProductoSeleccionado.Id,
            CompraProductoSeleccionado.Descripcion,
            cant,
            costo));

        TotalCompra = ItemsCompra.Sum(i => i.Subtotal);
        CompraCantidadTexto = "1";
        CompraCostoTexto = string.Empty;
    }

    [RelayCommand]
    private void QuitarItemCompra(CompraItemPos? item)
    {
        if (item is null) return;
        ItemsCompra.Remove(item);
        TotalCompra = ItemsCompra.Sum(i => i.Subtotal);
    }

    [RelayCommand]
    private async Task RegistrarCompraAsync()
    {
        MensajeCompras = string.Empty;
        if (CompraProveedorSeleccionado is null)
        {
            MensajeCompras = "Seleccioná un proveedor (creá uno en la pestaña Proveedores si no hay).";
            return;
        }

        if (ItemsCompra.Count == 0)
        {
            MensajeCompras = "Agregá al menos un producto a la compra.";
            return;
        }

        var req = new RegistrarCompraRequest(
            SucursalId: 1,
            ProveedorId: CompraProveedorSeleccionado.Id,
            UsuarioId: _api.UsuarioId,
            NumeroComprobante: string.IsNullOrWhiteSpace(CompraNumeroComprobante) ? null : CompraNumeroComprobante.Trim(),
            Observaciones: null,
            Items: ItemsCompra.Select(i => new CompraItemRequest(i.ProductoId, i.Cantidad, i.CostoUnitario)).ToList()
        );

        var (ok, data, error) = await _api.RegistrarCompraAsync(req);
        if (!ok || data is null)
        {
            MensajeCompras = $"Error al registrar compra: {error}";
            return;
        }

        ItemsCompra.Clear();
        TotalCompra = 0;
        CompraNumeroComprobante = string.Empty;
        await CargarComprasRecientesAsync();
        await CargarProductosAsync();
        MensajeCompras = $"Compra #{data.Id} registrada por ${data.Total:N2}. Stock y costos actualizados.";
    }

    [RelayCommand]
    private void NuevoProveedor()
    {
        LimpiarFormProveedor();
        MensajeProveedor = string.Empty;
    }

    [RelayCommand]
    private void EditarProveedor(ProveedorDto? prov)
    {
        if (prov is null) return;
        ProveedorEditandoId = prov.Id;
        TituloFormProveedor = $"Editando Proveedor #{prov.Id}";
        ProvRazonSocial = prov.RazonSocial;
        ProvCuit = prov.Cuit ?? string.Empty;
        ProvTelefono = prov.Telefono ?? string.Empty;
        ProvEmail = prov.Email ?? string.Empty;
        MensajeProveedor = string.Empty;
    }

    [RelayCommand]
    private async Task GuardarProveedorAsync()
    {
        MensajeProveedor = string.Empty;
        if (string.IsNullOrWhiteSpace(ProvRazonSocial))
        {
            MensajeProveedor = "La razón social es obligatoria.";
            return;
        }

        if (ProveedorEditandoId is null)
        {
            var (ok, id, error) = await _api.CrearProveedorAsync(new CrearProveedorRequest(
                ProvRazonSocial.Trim(),
                string.IsNullOrWhiteSpace(ProvCuit) ? null : ProvCuit.Trim(),
                string.IsNullOrWhiteSpace(ProvTelefono) ? null : ProvTelefono.Trim(),
                string.IsNullOrWhiteSpace(ProvEmail) ? null : ProvEmail.Trim()));

            if (!ok)
            {
                MensajeProveedor = $"Error al crear proveedor: {error}";
                return;
            }

            await CargarProveedoresAsync();
            CompraProveedorSeleccionado ??= Proveedores.FirstOrDefault();
            LimpiarFormProveedor();
            MensajeProveedor = $"Proveedor #{id} creado correctamente.";
        }
        else
        {
            var id = ProveedorEditandoId.Value;
            var (ok, error) = await _api.ActualizarProveedorAsync(id, new ActualizarProveedorRequest(
                ProvRazonSocial.Trim(),
                string.IsNullOrWhiteSpace(ProvCuit) ? null : ProvCuit.Trim(),
                string.IsNullOrWhiteSpace(ProvTelefono) ? null : ProvTelefono.Trim(),
                string.IsNullOrWhiteSpace(ProvEmail) ? null : ProvEmail.Trim(),
                Activo: true));

            if (!ok)
            {
                MensajeProveedor = $"Error al actualizar proveedor: {error}";
                return;
            }

            await CargarProveedoresAsync();
            LimpiarFormProveedor();
            MensajeProveedor = $"Proveedor #{id} actualizado correctamente.";
        }
    }

    [RelayCommand]
    private async Task EliminarProveedorAsync(ProveedorDto? prov)
    {
        if (prov is null) return;
        MensajeProveedor = string.Empty;

        var (ok, error) = await _api.EliminarProveedorAsync(prov.Id);
        if (!ok)
        {
            MensajeProveedor = $"Error al eliminar proveedor: {error}";
            return;
        }

        await CargarProveedoresAsync();
        if (ProveedorEditandoId == prov.Id)
            LimpiarFormProveedor();
        MensajeProveedor = $"Proveedor #{prov.Id} eliminado.";
    }

    private void LimpiarFormProveedor()
    {
        ProveedorEditandoId = null;
        TituloFormProveedor = "Nuevo Proveedor";
        ProvRazonSocial = string.Empty;
        ProvCuit = string.Empty;
        ProvTelefono = string.Empty;
        ProvEmail = string.Empty;
    }

    // --- Comandos de Reportes ---
    [RelayCommand]
    private async Task AbrirPanelReportesAsync()
    {
        LimpiarMensaje();
        CerrarTodosLosModales();
        MensajeReportes = string.Empty;
        if (string.IsNullOrWhiteSpace(FechaReporteTexto))
            FechaReporteTexto = DateTime.Now.ToString("yyyy-MM-dd");

        await CargarReportesAsync();
        MostrarPanelReportes = true;
    }

    [RelayCommand]
    private void CerrarPanelReportes()
    {
        MostrarPanelReportes = false;
    }

    [RelayCommand]
    private async Task CargarReportesAsync()
    {
        MensajeReportes = string.Empty;
        var resumen = await _api.ObtenerResumenDiarioAsync(FechaReporteTexto);
        if (resumen is null)
        {
            MensajeReportes = "No se pudo obtener el resumen diario (verificá el formato YYYY-MM-DD).";
        }
        else
        {
            ResumenDiario = resumen;
        }

        await CargarStockBajoReposicionAsync();
    }

    [RelayCommand]
    private void ExportarReportesCsv()
    {
        try
        {
            var carpeta = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SupermercadoERP",
                "reportes");
            Directory.CreateDirectory(carpeta);

            var fecha = string.IsNullOrWhiteSpace(FechaReporteTexto)
                ? DateTime.Now.ToString("yyyy-MM-dd")
                : FechaReporteTexto.Trim();

            var archivoVentas = Path.Combine(carpeta, $"ventas_{fecha}.csv");
            var sbVentas = new StringBuilder();
            sbVentas.AppendLine("Fecha,CantidadVentas,CantidadAnuladas,TotalVendido");
            if (ResumenDiario is not null)
            {
                var totalVendido = ResumenDiario.TotalVendido.ToString("0.00", CultureInfo.InvariantCulture);
                sbVentas.AppendLine($"{ResumenDiario.Fecha:yyyy-MM-dd},{ResumenDiario.CantidadVentas},{ResumenDiario.CantidadAnuladas},{totalVendido}");
                sbVentas.AppendLine();
                sbVentas.AppendLine("MedioPago,CantidadPagos,Total");
                foreach (var m in ResumenDiario.PorMedioPago)
                {
                    var totalMedio = m.Total.ToString("0.00", CultureInfo.InvariantCulture);
                    var medioEsc = m.MedioPago.Replace("\"", "\"\"");
                    sbVentas.AppendLine($"\"{medioEsc}\",{m.CantidadPagos},{totalMedio}");
                }
            }
            File.WriteAllText(archivoVentas, sbVentas.ToString(), Encoding.UTF8);

            var archivoStock = Path.Combine(carpeta, $"stock_bajo_{fecha}.csv");
            var sbStock = new StringBuilder();
            sbStock.AppendLine("ProductoId,CodigoBarras,Descripcion,CantidadActual,StockMinimo");
            foreach (var s in StockBajo)
            {
                var desc = (s.Descripcion ?? string.Empty).Replace("\"", "\"\"");
                var cod = (s.CodigoBarras ?? string.Empty).Replace("\"", "\"\"");
                var actual = s.CantidadActual.ToString("0.###", CultureInfo.InvariantCulture);
                var minimo = s.StockMinimo.ToString("0.###", CultureInfo.InvariantCulture);
                sbStock.AppendLine($"{s.ProductoId},\"{cod}\",\"{desc}\",{actual},{minimo}");
            }
            File.WriteAllText(archivoStock, sbStock.ToString(), Encoding.UTF8);

            MensajeReportes = $"CSV exportados en: {carpeta}";
        }
        catch (Exception ex)
        {
            MensajeReportes = $"Error al exportar CSV: {ex.Message}";
        }
    }

    // --- Comandos de Historial de Ventas ---
    [RelayCommand]
    private async Task AbrirPanelVentasAsync()
    {
        LimpiarMensaje();
        CerrarTodosLosModales();
        MensajeVentas = string.Empty;
        VentaSeleccionadaDetalle = null;
        await CargarVentasRecientesAsync();
        MostrarPanelVentas = true;
    }

    [RelayCommand]
    private void CerrarPanelVentas()
    {
        MostrarPanelVentas = false;
    }

    private async Task CargarVentasRecientesAsync()
    {
        var lista = await _api.ObtenerVentasRecientesAsync(50);
        VentasRecientes.Clear();
        foreach (var v in lista)
            VentasRecientes.Add(v);
    }

    [RelayCommand]
    private async Task VerDetalleVentaAsync(VentaResumenDto? venta)
    {
        if (venta is null) return;
        MensajeVentas = string.Empty;
        MotivoAnulacionTexto = string.Empty;
        VentaSeleccionadaDetalle = await _api.ObtenerVentaPorIdAsync(venta.Id);
        await CargarDevolucionesDeVentaAsync(VentaSeleccionadaDetalle);
    }

    [RelayCommand]
    private async Task AnularVentaAsync(VentaResumenDto? venta)
    {
        if (venta is null) return;
        MensajeVentas = string.Empty;
        VentaSeleccionadaDetalle = await _api.ObtenerVentaPorIdAsync(venta.Id);
        await CargarDevolucionesDeVentaAsync(VentaSeleccionadaDetalle);

        if (VentaSeleccionadaDetalle is null)
            return;

        if (VentaSeleccionadaDetalle.Estado != "COMPLETADA")
        {
            MensajeVentas = $"La venta #{venta.Id} ya está en estado {VentaSeleccionadaDetalle.Estado}.";
            return;
        }

        MensajeVentas = $"Ingresá el motivo de anulación de la venta #{venta.Id} en el panel derecho y presioná \"Confirmar Anulación\".";
    }

    // --- Comandos de POS ---
    [RelayCommand]
    private async Task AgregarProductoAsync()
    {
        LimpiarMensaje();
        var texto = CodigoBarrasInput.Trim();
        if (string.IsNullOrWhiteSpace(texto))
            return;

        var escaneo = BalanzaParser.Parsear(texto);
        var prod = await _api.BuscarProductoPorCodigoAsync(escaneo.CodigoBusqueda);

        if (prod is null && escaneo.EsEtiquetaBalanza)
        {
            // Fallback por si el código completo EAN-13 está cargado tal cual
            prod = await _api.BuscarProductoPorCodigoAsync(texto);
        }

        if (prod is null)
        {
            if (SugerenciasPos.Count == 1)
            {
                prod = SugerenciasPos[0];
            }
            else
            {
                MostrarError($"No se encontró producto exacto para '{texto}'. Seleccionalo de las sugerencias.");
                return;
            }
        }

        decimal cantidad = 1m;
        if (escaneo.CantidadOverride.HasValue && escaneo.CantidadOverride.Value > 0)
        {
            cantidad = escaneo.CantidadOverride.Value;
        }
        else if (escaneo.ImporteOverride.HasValue && escaneo.ImporteOverride.Value > 0 && prod.PrecioVenta > 0)
        {
            cantidad = Math.Round(escaneo.ImporteOverride.Value / prod.PrecioVenta, 3, MidpointRounding.AwayFromZero);
            if (cantidad <= 0) cantidad = 0.001m;
        }

        AgregarProductoAlCarrito(prod, cantidad);
    }

    [RelayCommand]
    private void SeleccionarSugerenciaPos(ProductoDto? prod)
    {
        if (prod is null) return;
        LimpiarMensaje();
        AgregarProductoAlCarrito(prod, 1m);
    }

    private void AgregarProductoAlCarrito(ProductoDto prod, decimal cantidad = 1m)
    {
        var existente = Carrito.FirstOrDefault(i => i.ProductoId == prod.Id);
        if (existente is not null)
        {
            existente.Cantidad += cantidad;
            RecalcularTotal();
        }
        else
        {
            Carrito.Add(new CartItemViewModel
            {
                ProductoId = prod.Id,
                Descripcion = prod.Descripcion,
                PrecioUnitario = prod.PrecioVenta,
                CostoUnitario = prod.PrecioCosto,
                IvaPorcentaje = prod.IvaPorcentaje,
                Cantidad = cantidad
            });
        }

        CodigoBarrasInput = string.Empty;
        SugerenciasPos.Clear();
        MostrarSugerenciasPos = false;
    }

    [RelayCommand]
    private void SumarCantidad(CartItemViewModel? item)
    {
        if (item is null) return;
        item.Cantidad += 1;
        RecalcularTotal();
    }

    [RelayCommand]
    private void RestarCantidad(CartItemViewModel? item)
    {
        if (item is null) return;
        if (item.Cantidad > 1)
        {
            item.Cantidad -= 1;
            RecalcularTotal();
        }
        else
        {
            Carrito.Remove(item);
        }
    }

    [RelayCommand]
    private void QuitarItem(CartItemViewModel? item)
    {
        if (item is not null)
            Carrito.Remove(item);
    }

    [RelayCommand]
    private void AgregarPagoParcial()
    {
        LimpiarMensaje();
        if (TotalVenta <= 0)
        {
            MostrarError("Agregá productos antes de cargar pagos.");
            return;
        }

        decimal monto;
        if (string.IsNullOrWhiteSpace(MontoPagoTexto))
        {
            monto = RestantePorPagar;
        }
        else if (!TryParseDecimal(MontoPagoTexto, out monto) || monto <= 0)
        {
            MostrarError("Ingresá un monto de pago válido (> 0).");
            return;
        }

        if (monto <= 0)
        {
            MostrarError("El total de la venta ya está cubierto.");
            return;
        }

        PagosCombinados.Add(new PagoPosItem(MedioPagoSeleccionado.Id, MedioPagoSeleccionado.Nombre, monto));
        MontoPagoTexto = string.Empty;
    }

    [RelayCommand]
    private void QuitarPagoParcial(PagoPosItem? pago)
    {
        if (pago is not null)
            PagosCombinados.Remove(pago);
    }

    [RelayCommand]
    private async Task CobrarAsync()
    {
        LimpiarMensaje();
        if (Carrito.Count == 0)
        {
            MostrarError("Agregá al menos un producto antes de cobrar.");
            return;
        }

        if (!HayCajaAbierta)
        {
            MostrarError("No hay una caja abierta. Abrí la caja antes de cobrar.");
            return;
        }

        if (CajaPerteneceAOtroUsuario)
        {
            MostrarError($"No podés cobrar: {_terminal.Nombre} tiene un turno abierto por otro cajero (usuario #{CajaActual!.UsuarioId}). Debe cerrarlo primero.");
            return;
        }

        if (!TryParseDecimal(DescuentoTexto, out var descuentoInput) || descuentoInput < 0)
        {
            MostrarError("El descuento debe ser un número mayor o igual a 0.");
            return;
        }

        if (TipoDescuentoSeleccionado == "%" && descuentoInput > 100m)
        {
            MostrarError("El descuento porcentual no puede superar el 100%.");
            return;
        }

        var items = new List<VentaItemRequest>();
        foreach (var i in Carrito)
        {
            if (!i.TieneDescuentoValido(out var descItem))
            {
                MostrarError($"Descuento inválido en '{i.Descripcion}' (debe ser entre $0 y ${i.ImporteBruto:N2}).");
                return;
            }
            items.Add(new VentaItemRequest(
                i.ProductoId,
                i.Cantidad,
                i.PrecioUnitario,
                i.CostoUnitario,
                i.IvaPorcentaje,
                descItem
            ));
        }

        var subtotal = items.Sum(i => (i.Cantidad * i.PrecioUnitario) - i.Descuento);
        var descuento = TipoDescuentoSeleccionado == "%"
            ? Math.Round(subtotal * (descuentoInput / 100m), 2, MidpointRounding.AwayFromZero)
            : descuentoInput;

        if (descuento > subtotal)
        {
            MostrarError("El descuento no puede superar el subtotal.");
            return;
        }

        var total = subtotal - descuento;
        List<VentaPagoRequest> pagos;
        string resumenMedio;

        if (PagosCombinados.Count > 0)
        {
            var sumaPagos = PagosCombinados.Sum(p => p.Monto);
            if (sumaPagos < total)
            {
                MostrarError($"Faltan ${(total - sumaPagos):N2} por cubrir en los pagos combinados.");
                return;
            }

            pagos = PagosCombinados
                .Select(p => new VentaPagoRequest(p.MedioPagoId, p.Monto, null))
                .ToList();
            resumenMedio = string.Join(" + ", PagosCombinados.Select(p => p.MedioPagoNombre).Distinct());
        }
        else
        {
            pagos = new() { new VentaPagoRequest(MedioPagoSeleccionado.Id, total, null) };
            resumenMedio = MedioPagoSeleccionado.Nombre;
        }

        var montoFiadoPos = pagos.Where(p => p.MedioPagoId == 6).Sum(p => p.Monto);
        if (montoFiadoPos > 0m && ClientePosSeleccionado is null)
        {
            MostrarError("Seleccioná un cliente para registrar un pago en Cuenta Corriente.");
            return;
        }

        var request = new RegistrarVentaRequest(
            SucursalId: _terminal.SucursalId,
            CajaId: CajaActual!.Id,
            UsuarioId: _api.UsuarioId,
            IdempotencyKey: _ventaIdempotencyKey ??= Guid.NewGuid(),
            Descuento: descuento,
            Items: items,
            Pagos: pagos,
            ClienteId: montoFiadoPos > 0m ? ClientePosSeleccionado!.Id : null
        );

        var (ok, data, error) = await _api.RegistrarVentaAsync(request);
        if (!ok || data is null)
        {
            MostrarError($"Error al registrar venta: {error}");
            return;
        }

        _ventaIdempotencyKey = null;
        UltimaVentaId = data.Id;
        Carrito.Clear();
        PagosCombinados.Clear();
        DescuentoTexto = "0";
        MontoPagoTexto = string.Empty;
        MontoRecibidoTexto = string.Empty;
        ClientePosSeleccionado = null;
        if (EsAdmin) _ = ActualizarContadorStockBajoAsync();
        MostrarOk($"Venta #{data.Id} registrada por ${data.Total:N2} ({resumenMedio}).");
    }

    [RelayCommand]
    private async Task ImprimirUltimoTicketAsync()
    {
        if (UltimaVentaId is null) return;
        LimpiarMensaje();
        var detalle = await _api.ObtenerVentaPorIdAsync(UltimaVentaId.Value);
        if (detalle is null)
        {
            MostrarError($"No se pudo cargar la venta #{UltimaVentaId} para imprimir.");
            return;
        }

        try
        {
            TicketService.GenerarYAbrirTicket(detalle);
            MostrarOk($"Ticket de venta #{detalle.Id} abierto para impresión.");
        }
        catch (Exception ex)
        {
            MostrarError($"Error al abrir ticket: {ex.Message}");
        }
    }

    [RelayCommand]
    private void ImprimirTicketSeleccionado()
    {
        if (VentaSeleccionadaDetalle is null) return;
        MensajeVentas = string.Empty;
        try
        {
            TicketService.GenerarYAbrirTicket(VentaSeleccionadaDetalle);
            MensajeVentas = $"Ticket de venta #{VentaSeleccionadaDetalle.Id} abierto para impresión.";
        }
        catch (Exception ex)
        {
            MensajeVentas = $"Error al abrir ticket: {ex.Message}";
        }
    }

    private void RecalcularTotal()
    {
        SubtotalVenta = Carrito.Sum(i => i.Subtotal);
        var raw = TryParseDecimal(DescuentoTexto, out var d) && d > 0 ? d : 0m;
        var calc = TipoDescuentoSeleccionado == "%"
            ? Math.Round(SubtotalVenta * (Math.Min(raw, 100m) / 100m), 2, MidpointRounding.AwayFromZero)
            : raw;
        DescuentoAplicadoMonto = Math.Min(calc, SubtotalVenta);
        TotalVenta = Math.Max(0, SubtotalVenta - DescuentoAplicadoMonto);
        OnPropertyChanged(nameof(Vuelto));
        OnPropertyChanged(nameof(RestantePorPagar));
        OnPropertyChanged(nameof(MostrarDescuentoPorcentaje));
    }

    private static bool TryParseDecimal(string? texto, out decimal valor)
    {
        return decimal.TryParse(
            (texto ?? string.Empty).Replace(',', '.'),
            NumberStyles.Any,
            CultureInfo.InvariantCulture,
            out valor);
    }

    private void MostrarError(string msg)
    {
        EsError = true;
        MensajeEstado = msg;
    }

    private void MostrarOk(string msg)
    {
        EsError = false;
        MensajeEstado = msg;
    }

    private void LimpiarMensaje()
    {
        MensajeEstado = string.Empty;
        EsError = false;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostrarLogin))]
    private bool _requiereSetup;

    [ObservableProperty]
    private string _setupUsername = "admin";

    [ObservableProperty]
    private string _setupPassword = string.Empty;

    [ObservableProperty]
    private string _setupConfirmarPassword = string.Empty;

    public bool MostrarLogin => !EstaAutenticado && !RequiereSetup;

    partial void OnEstaAutenticadoChanged(bool value) => OnPropertyChanged(nameof(MostrarLogin));

    private async Task VerificarSetupInicialAsync()
    {
        RequiereSetup = await _api.RequiereSetupAsync();
    }

    [RelayCommand]
    private async Task CompletarSetupInicialAsync()
    {
        if (string.IsNullOrWhiteSpace(SetupUsername))
        {
            MensajeEstado = "Ingresá un nombre de usuario.";
            return;
        }
        if (string.IsNullOrWhiteSpace(SetupPassword) || SetupPassword.Length < 4)
        {
            MensajeEstado = "La contraseña debe tener al menos 4 caracteres.";
            return;
        }
        if (SetupPassword != SetupConfirmarPassword)
        {
            MensajeEstado = "Las contraseñas no coinciden.";
            return;
        }

        var (ok, msg) = await _api.SetupInicialAsync(SetupUsername.Trim(), SetupPassword);
        if (!ok)
        {
            MensajeEstado = msg;
            return;
        }

        Username = SetupUsername.Trim();
        Password = string.Empty;
        SetupPassword = string.Empty;
        SetupConfirmarPassword = string.Empty;
        RequiereSetup = false;
        MensajeEstado = "Administrador creado. Ingresá con tu nueva contraseña.";
    }
}
