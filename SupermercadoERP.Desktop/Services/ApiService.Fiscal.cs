using System;
using System.Collections.Generic;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace SupermercadoERP.Desktop.Services;

public record ConfiguracionFiscalDto(
    string RazonSocial,
    string Cuit,
    string CondicionIva,
    int PuntoVenta,
    string? IngresosBrutos,
    string? InicioActividades,
    string? DomicilioComercial,
    string ModoAfip,
    string? CertificadoPfxPath,
    bool TienePasswordCertificado
);

public record ComprobanteFiscalDto(
    long Id,
    long? VentaId,
    short TipoComprobanteAfip,
    string Letra,
    int PuntoVenta,
    long NumeroComprobante,
    string Cae,
    string? CaeVencimiento,
    string FechaEmision,
    decimal ImporteTotal,
    string Modo,
    string Resultado,
    string QrUrl
)
{
    public string NumeroFormateado => $"{Letra} {PuntoVenta:D4}-{NumeroComprobante:D8}";
}

public record ResultadoFacturaDto(
    long ComprobanteId,
    short TipoComprobanteAfip,
    string Letra,
    int PuntoVenta,
    long NumeroComprobante,
    string Cae,
    string CaeVencimiento,
    decimal ImporteNeto,
    decimal ImporteIva,
    decimal ImporteExento,
    decimal ImporteTributos,
    decimal ImporteTotal,
    string QrUrl,
    string Modo,
    string Resultado,
    string? Observaciones
);

public partial class ApiService
{
    public async Task<ConfiguracionFiscalDto?> GetConfigFiscalAsync()
    {
        try
        {
            return await _http.GetFromJsonAsync<ConfiguracionFiscalDto>("/api/v1/fiscal/config");
        }
        catch { return null; }
    }

    public async Task<(bool Ok, string Mensaje)> GuardarConfigFiscalAsync(object payload)
    {
        try
        {
            var resp = await _http.PutAsJsonAsync("/api/v1/fiscal/config", payload);
            if (resp.IsSuccessStatusCode)
                return (true, "Configuración fiscal guardada.");
            var body = await resp.Content.ReadAsStringAsync();
            return (false, $"Error ({(int)resp.StatusCode}): {body}");
        }
        catch (Exception ex)
        {
            return (false, $"Error de conexión: {ex.Message}");
        }
    }

    public async Task<(bool Ok, ResultadoFacturaDto? Data, string Mensaje)> EmitirFacturaVentaAsync(long ventaId)
    {
        try
        {
            var resp = await _http.PostAsync($"/api/v1/fiscal/ventas/{ventaId}/emitir", null);
            if (resp.IsSuccessStatusCode)
            {
                var data = await resp.Content.ReadFromJsonAsync<ResultadoFacturaDto>();
                return (true, data, "Comprobante emitido.");
            }
            var body = await resp.Content.ReadAsStringAsync();
            try
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("error", out var err))
                    return (false, null, err.GetString() ?? body);
            }
            catch { }
            return (false, null, $"Error ({(int)resp.StatusCode}): {body}");
        }
        catch (Exception ex)
        {
            return (false, null, $"Error de conexión: {ex.Message}");
        }
    }

    public async Task<List<ComprobanteFiscalDto>> ListarComprobantesFiscalesAsync(int limite = 50)
    {
        try
        {
            return await _http.GetFromJsonAsync<List<ComprobanteFiscalDto>>($"/api/v1/fiscal/comprobantes?limite={limite}")
                   ?? new List<ComprobanteFiscalDto>();
        }
        catch { return new List<ComprobanteFiscalDto>(); }
    }
}
