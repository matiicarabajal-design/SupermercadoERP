using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using SupermercadoERP.Api.Services;

namespace SupermercadoERP.Api.Controllers;

[ApiController]
[Route("api/v1/auditoria")]
[Authorize]
public class AuditoriaController : ControllerBase
{
    private readonly IConfiguration _config;
    private readonly AuditoriaService _auditoria;

    public AuditoriaController(IConfiguration config, AuditoriaService auditoria)
    {
        _config = config;
        _auditoria = auditoria;
    }

    private string ConnStr => _config.GetConnectionString("DefaultConnection")!;

    public record RegistrarEventoRequest(
        string Accion,
        string Entidad,
        string? EntidadId,
        string? Detalle,
        string? TerminalNombre);

    [HttpPost]
    public async Task<IActionResult> Registrar([FromBody] RegistrarEventoRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Accion) || string.IsNullOrWhiteSpace(req.Entidad))
            return BadRequest(new { error = "Accion y Entidad son obligatorios." });

        var uidClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        long? uid = long.TryParse(uidClaim, out var parsed) ? parsed : null;
        var uname = User.Identity?.Name ?? "DESCONOCIDO";
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        await _auditoria.RegistrarAsync(
            uid, uname, req.Accion.Trim().ToUpperInvariant(),
            req.Entidad.Trim().ToUpperInvariant(),
            req.EntidadId, req.Detalle, req.TerminalNombre, ip);

        return Ok(new { ok = true });
    }

    [HttpGet]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Listar([FromQuery] int limite = 100, [FromQuery] string? accion = null)
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            SELECT id, usuario_nombre, terminal_nombre, accion, entidad, entidad_id, detalle, ip_origen, creado_en
            FROM public.auditoria_eventos
            WHERE (@acc IS NULL OR accion = @acc)
            ORDER BY id DESC
            LIMIT @lim;", conn);

        cmd.Parameters.AddWithValue("acc", string.IsNullOrWhiteSpace(accion) ? DBNull.Value : accion.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("lim", Math.Clamp(limite, 1, 500));

        var lista = new List<object>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            lista.Add(new
            {
                id = r.GetInt64(0),
                usuario = r.GetString(1),
                terminal = r.IsDBNull(2) ? "" : r.GetString(2),
                accion = r.GetString(3),
                entidad = r.GetString(4),
                entidadId = r.IsDBNull(5) ? "" : r.GetString(5),
                detalle = r.IsDBNull(6) ? "" : r.GetString(6),
                ip = r.IsDBNull(7) ? "" : r.GetString(7),
                creadoEn = r.GetDateTime(8)
            });
        }
        return Ok(lista);
    }
}
