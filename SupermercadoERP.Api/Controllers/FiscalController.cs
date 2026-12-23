using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using SupermercadoERP.Api.Services;

namespace SupermercadoERP.Api.Controllers;

[ApiController]
[Route("api/v1/fiscal")]
[Authorize]
public class FiscalController : ControllerBase
{
    private readonly IConfiguration _config;
    private readonly AfipService _afip;

    public FiscalController(IConfiguration config, AfipService afip)
    {
        _config = config;
        _afip = afip;
    }

    private string ConnStr => _config.GetConnectionString("DefaultConnection")!;

    [HttpGet("config")]
    public async Task<ActionResult<ConfiguracionFiscalDto>> GetConfig()
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            SELECT razon_social, cuit, condicion_iva, punto_venta, ingresos_brutos,
                   inicio_actividades, domicilio_comercial, modo_afip, certificado_pfx_path,
                   (certificado_password IS NOT NULL AND certificado_password <> '')
            FROM public.configuracion_fiscal WHERE id = 1;", conn);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return NotFound();

        return Ok(new ConfiguracionFiscalDto(
            r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt32(3),
            r.IsDBNull(4) ? null : r.GetString(4),
            r.IsDBNull(5) ? null : DateOnly.FromDateTime(r.GetDateTime(5)),
            r.IsDBNull(6) ? null : r.GetString(6),
            r.GetString(7),
            r.IsDBNull(8) ? null : r.GetString(8),
            r.GetBoolean(9)));
    }

    public record ActualizarConfigFiscalRequest(
        string RazonSocial, string Cuit, string CondicionIva, int PuntoVenta,
        string? IngresosBrutos, DateOnly? InicioActividades, string? DomicilioComercial,
        string ModoAfip, string? CertificadoPfxPath, string? CertificadoPassword);

    [HttpPut("config")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> PutConfig([FromBody] ActualizarConfigFiscalRequest req)
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            UPDATE public.configuracion_fiscal
            SET razon_social = @rs, cuit = @cuit, condicion_iva = @iva, punto_venta = @pv,
                ingresos_brutos = @iibb, inicio_actividades = @ini, domicilio_comercial = @dom,
                modo_afip = @modo, certificado_pfx_path = @pfx,
                certificado_password = CASE WHEN @pwd IS NOT NULL AND @pwd <> '' THEN @pwd ELSE certificado_password END,
                wsaa_token = NULL, wsaa_sign = NULL, wsaa_expira_en = NULL,
                actualizado_en = NOW()
            WHERE id = 1;", conn);

        cmd.Parameters.AddWithValue("rs", req.RazonSocial.Trim());
        cmd.Parameters.AddWithValue("cuit", req.Cuit.Trim());
        cmd.Parameters.AddWithValue("iva", req.CondicionIva);
        cmd.Parameters.AddWithValue("pv", req.PuntoVenta);
        cmd.Parameters.Add("iibb", NpgsqlTypes.NpgsqlDbType.Varchar).Value = (object?)req.IngresosBrutos ?? DBNull.Value;
        cmd.Parameters.Add("ini", NpgsqlTypes.NpgsqlDbType.Date).Value = req.InicioActividades.HasValue ? req.InicioActividades.Value.ToDateTime(TimeOnly.MinValue) : DBNull.Value;
        cmd.Parameters.Add("dom", NpgsqlTypes.NpgsqlDbType.Varchar).Value = (object?)req.DomicilioComercial ?? DBNull.Value;
        cmd.Parameters.AddWithValue("modo", req.ModoAfip);
        cmd.Parameters.Add("pfx", NpgsqlTypes.NpgsqlDbType.Varchar).Value = (object?)req.CertificadoPfxPath ?? DBNull.Value;
        cmd.Parameters.Add("pwd", NpgsqlTypes.NpgsqlDbType.Varchar).Value = (object?)req.CertificadoPassword ?? DBNull.Value;

        await cmd.ExecuteNonQueryAsync();
        return Ok(new { mensaje = "Configuración fiscal actualizada." });
    }

    [HttpPost("ventas/{ventaId:long}/emitir")]
    public async Task<ActionResult<ResultadoComprobanteFiscal>> EmitirFactura(long ventaId, CancellationToken ct)
    {
        try
        {
            var res = await _afip.EmitirFacturaVentaAsync(ventaId, ct);
            return Ok(res);
        }
        catch (KeyNotFoundException ex) { return NotFound(new { error = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("comprobantes")]
    public async Task<IActionResult> ListarComprobantes([FromQuery] int limite = 50)
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            SELECT id, venta_id, tipo_comprobante_afip, letra, punto_venta, numero_comprobante,
                   cae, cae_vencimiento, fecha_emision, importe_total, modo, resultado, qr_url
            FROM public.comprobantes_fiscales
            ORDER BY id DESC LIMIT @lim;", conn);
        cmd.Parameters.AddWithValue("lim", Math.Clamp(limite, 1, 200));

        var lista = new List<object>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            lista.Add(new
            {
                id = r.GetInt64(0),
                ventaId = r.IsDBNull(1) ? (long?)null : r.GetInt64(1),
                tipoComprobanteAfip = r.GetInt16(2),
                letra = r.GetString(3),
                puntoVenta = r.GetInt32(4),
                numeroComprobante = r.GetInt64(5),
                cae = r.IsDBNull(6) ? "" : r.GetString(6),
                caeVencimiento = r.IsDBNull(7) ? (DateOnly?)null : DateOnly.FromDateTime(r.GetDateTime(7)),
                fechaEmision = DateOnly.FromDateTime(r.GetDateTime(8)),
                importeTotal = r.GetDecimal(9),
                modo = r.GetString(10),
                resultado = r.GetString(11),
                qrUrl = r.IsDBNull(12) ? "" : r.GetString(12)
            });
        }
        return Ok(lista);
    }
}
