using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace SupermercadoERP.Desktop.Services;

public partial class ApiService
{
    private readonly HttpClient _http;

    public string? Token { get; private set; }
    public long UsuarioId { get; private set; }
    public string? Username { get; private set; }
    public string? Rol { get; private set; }
    public string? UltimoErrorLogin { get; private set; }

    public ApiService(string baseUrl = IpcTransport.LocalUri)
    {
        _http = IpcTransport.CrearHttpClient(baseUrl);
    }

    public async Task<LoginResponse?> LoginAsync(string username, string password)
    {
        HttpResponseMessage response;
        UltimoErrorLogin = null;
        try
        {
            response = await _http.PostAsJsonAsync("/api/v1/auth/login", new { username, password });
        }
        catch (HttpRequestException ex)
        {
            UltimoErrorLogin = $"Sin conexión con la API IPC: {ex.Message}";
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            UltimoErrorLogin = response.StatusCode == System.Net.HttpStatusCode.Unauthorized
                ? "Usuario o contraseña incorrectos."
                : $"Error de autenticación (HTTP {(int)response.StatusCode}).";
            return null;
        }

        var data = await response.Content.ReadFromJsonAsync<LoginResponse>();
        if (data is not null)
        {
            Token = data.Token;
            UsuarioId = data.UsuarioId;
            Username = data.Username;
            Rol = data.Rol;
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", data.Token);
        }

        return data;
    }

    // --- Usuarios ---
    public async Task<List<UsuarioResumenDto>> ObtenerUsuariosAsync()
    {
        var response = await _http.GetAsync("/api/v1/auth/usuarios");
        if (!response.IsSuccessStatusCode)
            return new List<UsuarioResumenDto>();

        return await response.Content.ReadFromJsonAsync<List<UsuarioResumenDto>>() ?? new List<UsuarioResumenDto>();
    }

    public async Task<(bool Ok, long? Id, string? Error)> CrearUsuarioAsync(CrearUsuarioRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/auth/usuarios", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<CrearUsuarioResponse>();
        return (true, data?.Id, null);
    }

    public async Task<(bool Ok, string? Error)> ActualizarUsuarioAsync(long id, ActualizarUsuarioRequest request)
    {
        var response = await _http.PutAsJsonAsync($"/api/v1/auth/usuarios/{id}", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> CambiarPasswordUsuarioAsync(long id, string nuevaPassword)
    {
        var response = await _http.PutAsJsonAsync($"/api/v1/auth/usuarios/{id}/password", nuevaPassword);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        return (true, null);
    }

    // --- Categorías ---
    public async Task<List<CategoriaDto>> ObtenerCategoriasAsync()
    {
        var response = await _http.GetAsync("/api/v1/categorias");
        if (!response.IsSuccessStatusCode)
            return new List<CategoriaDto>();

        return await response.Content.ReadFromJsonAsync<List<CategoriaDto>>() ?? new List<CategoriaDto>();
    }

    public async Task<(bool Ok, long? Id, string? Error)> CrearCategoriaAsync(CrearCategoriaRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/categorias", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<CrearCategoriaResponse>();
        return (true, data?.Id, null);
    }

    public async Task<(bool Ok, string? Error)> ActualizarCategoriaAsync(long id, ActualizarCategoriaRequest request)
    {
        var response = await _http.PutAsJsonAsync($"/api/v1/categorias/{id}", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> EliminarCategoriaAsync(long id)
    {
        var response = await _http.DeleteAsync($"/api/v1/categorias/{id}");
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        return (true, null);
    }

    // --- Productos ---
    public async Task<List<ProductoDto>> ObtenerProductosAsync()
    {
        var response = await _http.GetAsync("/api/v1/productos");
        if (!response.IsSuccessStatusCode)
            return new List<ProductoDto>();

        return await response.Content.ReadFromJsonAsync<List<ProductoDto>>() ?? new List<ProductoDto>();
    }

    public async Task<ProductoDto?> BuscarProductoPorCodigoAsync(string codigoBarras)
    {
        var response = await _http.GetAsync($"/api/v1/productos/codigo/{Uri.EscapeDataString(codigoBarras)}");
        if (!response.IsSuccessStatusCode)
            return null;

        return await response.Content.ReadFromJsonAsync<ProductoDto>();
    }

    public async Task<(bool Ok, long? Id, string? Error)> CrearProductoAsync(CrearProductoRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/productos", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<CrearProductoResponse>();
        return (true, data?.Id, null);
    }

    public async Task<(bool Ok, string? Error)> ActualizarProductoAsync(long id, ActualizarProductoRequest request)
    {
        var response = await _http.PutAsJsonAsync($"/api/v1/productos/{id}", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> EliminarProductoAsync(long id)
    {
        var response = await _http.DeleteAsync($"/api/v1/productos/{id}");
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        return (true, null);
    }

    public async Task<(bool Ok, List<PreviewAjusteProductoDto>? Data, string? Error)> PreviewAjustePreciosAsync(AjustePreciosRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/productos/ajustar-precios/preview", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<List<PreviewAjusteProductoDto>>() ?? new List<PreviewAjusteProductoDto>();
        return (true, data, null);
    }

    public async Task<(bool Ok, AjustePreciosResultadoDto? Data, string? Error)> AplicarAjustePreciosAsync(AjustePreciosRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/productos/ajustar-precios", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<AjustePreciosResultadoDto>();
        return (true, data, null);
    }

    public async Task<List<HistorialAjustePreciosDto>> ObtenerHistorialAjustesPreciosAsync(int limite = 30)
    {
        var response = await _http.GetAsync($"/api/v1/productos/ajustar-precios/historial?limite={limite}");
        if (!response.IsSuccessStatusCode)
            return new List<HistorialAjustePreciosDto>();

        return await response.Content.ReadFromJsonAsync<List<HistorialAjustePreciosDto>>() ?? new List<HistorialAjustePreciosDto>();
    }

    // --- Stock ---
    public async Task<StockDto?> ObtenerStockAsync(long sucursalId, long productoId)
    {
        var response = await _http.GetAsync($"/api/v1/stock/{sucursalId}/{productoId}");
        if (!response.IsSuccessStatusCode)
            return null;

        return await response.Content.ReadFromJsonAsync<StockDto>();
    }

    public async Task<List<MovimientoStockDto>> ObtenerMovimientosStockAsync(long productoId)
    {
        var response = await _http.GetAsync($"/api/v1/stock/movimientos/producto/{productoId}");
        if (!response.IsSuccessStatusCode)
            return new List<MovimientoStockDto>();

        return await response.Content.ReadFromJsonAsync<List<MovimientoStockDto>>() ?? new List<MovimientoStockDto>();
    }

    public async Task<(bool Ok, long? Id, string? Error)> RegistrarMovimientoStockAsync(RegistrarMovimientoStockRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/stock/movimientos", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<RegistrarMovimientoStockResponse>();
        return (true, data?.Id, null);
    }

    // --- Ventas ---
    public async Task<(bool Ok, RegistrarVentaResponse? Data, string? Error)> RegistrarVentaAsync(RegistrarVentaRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/ventas", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<RegistrarVentaResponse>();
        return (true, data, null);
    }

    public async Task<List<VentaResumenDto>> ObtenerVentasRecientesAsync(int limite = 50)
    {
        var response = await _http.GetAsync($"/api/v1/ventas?limite={limite}");
        if (!response.IsSuccessStatusCode)
            return new List<VentaResumenDto>();

        return await response.Content.ReadFromJsonAsync<List<VentaResumenDto>>() ?? new List<VentaResumenDto>();
    }

    public async Task<VentaDetalleDto?> ObtenerVentaPorIdAsync(long id)
    {
        var response = await _http.GetAsync($"/api/v1/ventas/{id}");
        if (!response.IsSuccessStatusCode)
            return null;

        return await response.Content.ReadFromJsonAsync<VentaDetalleDto>();
    }

    public async Task<(bool Ok, string? Error)> AnularVentaAsync(long id, string? motivo = null)
    {
        var response = await _http.PostAsJsonAsync($"/api/v1/ventas/{id}/anular", new AnularVentaRequest(motivo));
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        return (true, null);
    }

    public async Task<List<DevolucionResumenDto>> ObtenerDevolucionesVentaAsync(long ventaId)
    {
        var response = await _http.GetAsync($"/api/v1/ventas/{ventaId}/devoluciones");
        if (!response.IsSuccessStatusCode)
            return new List<DevolucionResumenDto>();

        return await response.Content.ReadFromJsonAsync<List<DevolucionResumenDto>>() ?? new List<DevolucionResumenDto>();
    }

    public async Task<(bool Ok, RegistrarDevolucionResponse? Data, string? Error)> RegistrarDevolucionAsync(long ventaId, RegistrarDevolucionRequest request)
    {
        var response = await _http.PostAsJsonAsync($"/api/v1/ventas/{ventaId}/devoluciones", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<RegistrarDevolucionResponse>();
        return (true, data, null);
    }

    // --- Cajas ---
    public async Task<CajaDto?> ObtenerCajaAbiertaAsync(long sucursalId = 1, short numeroCaja = 1)
    {
        var response = await _http.GetAsync($"/api/v1/cajas/abierta/{sucursalId}/{numeroCaja}");
        if (!response.IsSuccessStatusCode)
            return null;

        return await response.Content.ReadFromJsonAsync<CajaDto>();
    }

    public async Task<(bool Ok, long? CajaId, string? Error)> AbrirCajaAsync(AbrirCajaRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/cajas/abrir", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<AbrirCajaResponse>();
        return (true, data?.Id, null);
    }

    public async Task<(bool Ok, CajaDto? Data, string? Error)> CerrarCajaAsync(long cajaId, CerrarCajaRequest request)
    {
        var response = await _http.PostAsJsonAsync($"/api/v1/cajas/{cajaId}/cerrar", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<CajaDto>();
        return (true, data, null);
    }

    public async Task<List<CajaResumenDto>> ObtenerHistorialCajasAsync(int limite = 30)
    {
        var response = await _http.GetAsync($"/api/v1/cajas/historial?limite={limite}");
        if (!response.IsSuccessStatusCode)
            return new List<CajaResumenDto>();

        return await response.Content.ReadFromJsonAsync<List<CajaResumenDto>>() ?? new List<CajaResumenDto>();
    }

    public async Task<ArqueoCajaDto?> ObtenerArqueoCajaAsync(long cajaId)
    {
        var response = await _http.GetAsync($"/api/v1/cajas/{cajaId}/arqueo");
        if (!response.IsSuccessStatusCode)
            return null;

        return await response.Content.ReadFromJsonAsync<ArqueoCajaDto>();
    }

    public async Task<List<MovimientoCajaDto>> ObtenerMovimientosCajaAsync(long cajaId)
    {
        var response = await _http.GetAsync($"/api/v1/cajas/{cajaId}/movimientos");
        if (!response.IsSuccessStatusCode)
            return new List<MovimientoCajaDto>();

        return await response.Content.ReadFromJsonAsync<List<MovimientoCajaDto>>() ?? new List<MovimientoCajaDto>();
    }

    public async Task<(bool Ok, long? Id, string? Error)> RegistrarMovimientoCajaAsync(long cajaId, CrearMovimientoCajaRequest request)
    {
        var response = await _http.PostAsJsonAsync($"/api/v1/cajas/{cajaId}/movimientos", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<CrearMovimientoCajaResponse>();
        return (true, data?.Id, null);
    }

    // --- Reportes ---
    public async Task<ResumenVentasDiarioDto?> ObtenerResumenDiarioAsync(string? fecha = null)
    {
        var url = string.IsNullOrWhiteSpace(fecha)
            ? "/api/v1/reportes/ventas-diarias"
            : $"/api/v1/reportes/ventas-diarias?fecha={Uri.EscapeDataString(fecha.Trim())}";

        var response = await _http.GetAsync(url);
        if (!response.IsSuccessStatusCode)
            return null;

        return await response.Content.ReadFromJsonAsync<ResumenVentasDiarioDto>();
    }

    public async Task<List<StockBajoDto>> ObtenerStockBajoAsync(long sucursalId = 1, bool incluirSinMinimo = false)
    {
        var qs = $"sucursalId={sucursalId}&incluirSinMinimo={(incluirSinMinimo ? "true" : "false")}";
        var response = await _http.GetAsync($"/api/v1/reportes/stock-bajo?{qs}");
        if (!response.IsSuccessStatusCode)
            return new List<StockBajoDto>();

        return await response.Content.ReadFromJsonAsync<List<StockBajoDto>>() ?? new List<StockBajoDto>();
    }

    public async Task<(bool Ok, string? Error)> ActualizarStockMinimoAsync(long productoId, decimal stockMinimo)
    {
        var response = await _http.PutAsJsonAsync(
            $"/api/v1/productos/{productoId}/stock-minimo",
            new ActualizarStockMinimoRequest(stockMinimo));
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        return (true, null);
    }

    // --- Proveedores ---
    public async Task<List<ProveedorDto>> ObtenerProveedoresAsync()
    {
        var response = await _http.GetAsync("/api/v1/proveedores");
        if (!response.IsSuccessStatusCode)
            return new List<ProveedorDto>();

        return await response.Content.ReadFromJsonAsync<List<ProveedorDto>>() ?? new List<ProveedorDto>();
    }

    public async Task<(bool Ok, long? Id, string? Error)> CrearProveedorAsync(CrearProveedorRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/proveedores", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<CrearProveedorResponse>();
        return (true, data?.Id, null);
    }

    public async Task<(bool Ok, string? Error)> ActualizarProveedorAsync(long id, ActualizarProveedorRequest request)
    {
        var response = await _http.PutAsJsonAsync($"/api/v1/proveedores/{id}", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> EliminarProveedorAsync(long id)
    {
        var response = await _http.DeleteAsync($"/api/v1/proveedores/{id}");
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        return (true, null);
    }

    // --- Compras ---
    public async Task<List<CompraResumenDto>> ObtenerComprasRecientesAsync(int limite = 50)
    {
        var response = await _http.GetAsync($"/api/v1/compras?limite={limite}");
        if (!response.IsSuccessStatusCode)
            return new List<CompraResumenDto>();

        return await response.Content.ReadFromJsonAsync<List<CompraResumenDto>>() ?? new List<CompraResumenDto>();
    }

    public async Task<(bool Ok, RegistrarCompraResponse? Data, string? Error)> RegistrarCompraAsync(RegistrarCompraRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/compras", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<RegistrarCompraResponse>();
        return (true, data, null);
    }

    public async Task<bool> RequiereSetupAsync()
    {
        try
        {
            var resp = await _http.GetAsync("api/v1/auth/requiere-setup");
            if (!resp.IsSuccessStatusCode) return false;
            var json = await resp.Content.ReadAsStringAsync();
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("requiereSetup", out var prop) && prop.GetBoolean();
        }
        catch
        {
            return false;
        }
    }

    public async Task<(bool Ok, string Mensaje)> SetupInicialAsync(string username, string password)
    {
        try
        {
            var resp = await _http.PostAsJsonAsync("api/v1/auth/setup-inicial", new { Username = username, Password = password });
            if (resp.IsSuccessStatusCode)
                return (true, "Administrador creado correctamente.");

            var body = await resp.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(body) ? $"Error HTTP {(int)resp.StatusCode}" : body);
        }
        catch (Exception ex)
        {
            return (false, $"No se pudo conectar con la API: {ex.Message}");
        }
    }

    // --- Clientes y Cuenta Corriente ---
    public async Task<List<ClienteDto>> ObtenerClientesAsync(bool incluirInactivos = false, string? buscar = null)
    {
        var qs = new List<string>();
        if (incluirInactivos) qs.Add("incluirInactivos=true");
        if (!string.IsNullOrWhiteSpace(buscar)) qs.Add($"buscar={Uri.EscapeDataString(buscar.Trim())}");
        var url = "/api/v1/clientes" + (qs.Count > 0 ? "?" + string.Join("&", qs) : "");

        var response = await _http.GetAsync(url);
        if (!response.IsSuccessStatusCode)
            return new List<ClienteDto>();

        return await response.Content.ReadFromJsonAsync<List<ClienteDto>>() ?? new List<ClienteDto>();
    }

    public async Task<ResumenCuentaCorrienteDto?> ObtenerResumenClientesAsync()
    {
        var response = await _http.GetAsync("/api/v1/clientes/resumen");
        if (!response.IsSuccessStatusCode)
            return null;

        return await response.Content.ReadFromJsonAsync<ResumenCuentaCorrienteDto>();
    }

    public async Task<(bool Ok, long? Id, string? Error)> CrearClienteAsync(CrearClienteRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/clientes", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<CrearClienteResponse>();
        return (true, data?.Id, null);
    }

    public async Task<(bool Ok, string? Error)> ActualizarClienteAsync(long id, ActualizarClienteRequest request)
    {
        var response = await _http.PutAsJsonAsync($"/api/v1/clientes/{id}", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> EliminarClienteAsync(long id)
    {
        var response = await _http.DeleteAsync($"/api/v1/clientes/{id}");
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        return (true, null);
    }

    public async Task<List<MovimientoCuentaCorrienteDto>> ObtenerMovimientosClienteAsync(long clienteId, int limite = 100)
    {
        var response = await _http.GetAsync($"/api/v1/clientes/{clienteId}/movimientos?limite={limite}");
        if (!response.IsSuccessStatusCode)
            return new List<MovimientoCuentaCorrienteDto>();

        return await response.Content.ReadFromJsonAsync<List<MovimientoCuentaCorrienteDto>>() ?? new List<MovimientoCuentaCorrienteDto>();
    }

    public async Task<(bool Ok, MovimientoClienteResultadoDto? Data, string? Error)> RegistrarPagoClienteAsync(long clienteId, RegistrarPagoClienteRequest request)
    {
        var response = await _http.PostAsJsonAsync($"/api/v1/clientes/{clienteId}/pagos", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<MovimientoClienteResultadoDto>();
        return (true, data, null);
    }

    public async Task<(bool Ok, MovimientoClienteResultadoDto? Data, string? Error)> AjustarSaldoClienteAsync(long clienteId, AjustarSaldoClienteRequest request)
    {
        var response = await _http.PostAsJsonAsync($"/api/v1/clientes/{clienteId}/ajustar-saldo", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<MovimientoClienteResultadoDto>();
        return (true, data, null);
    }

    // --- Importación / Exportación CSV ---
    public async Task<(bool Ok, byte[]? Bytes, string? FileName, string? Error)> ExportarProductosCsvAsync(long sucursalId = 1)
    {
        var response = await _http.GetAsync($"/api/v1/productos/exportar-csv?sucursalId={sucursalId}");
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var bytes = await response.Content.ReadAsByteArrayAsync();
        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                       ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
        return (true, bytes, fileName, null);
    }

    public async Task<(bool Ok, ImportarProductosResultadoDto? Data, string? Error)> PreviewImportarProductosCsvAsync(ImportarProductosCsvRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/productos/importar-csv/preview", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<ImportarProductosResultadoDto>();
        return (true, data, null);
    }

    public async Task<(bool Ok, ImportarProductosResultadoDto? Data, string? Error)> ImportarProductosCsvAsync(ImportarProductosCsvRequest request)
    {
        var response = await _http.PostAsJsonAsync("/api/v1/productos/importar-csv", request);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var data = await response.Content.ReadFromJsonAsync<ImportarProductosResultadoDto>();
        return (true, data, null);
    }

    public async Task<(bool Ok, byte[]? Bytes, string? FileName, string? Error)> ExportarCierresCajaCsvAsync(string? desde = null, string? hasta = null, int limite = 500)
    {
        var qs = new List<string> { $"limite={limite}" };
        if (!string.IsNullOrWhiteSpace(desde)) qs.Add($"desde={Uri.EscapeDataString(desde.Trim())}");
        if (!string.IsNullOrWhiteSpace(hasta)) qs.Add($"hasta={Uri.EscapeDataString(hasta.Trim())}");
        var url = "/api/v1/cajas/exportar-csv?" + string.Join("&", qs);

        var response = await _http.GetAsync(url);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync();
            return (false, null, null, string.IsNullOrWhiteSpace(err) ? response.ReasonPhrase : err);
        }

        var bytes = await response.Content.ReadAsByteArrayAsync();
        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                       ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
        return (true, bytes, fileName, null);
    }
}
