using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using SupermercadoERP.Api.Services;

namespace SupermercadoERP.Api.Controllers;

[ApiController]
[Route("api/v1/seguridad")]
[Authorize]
public class SeguridadController : ControllerBase
{
    private readonly IConfiguration _config;
    private readonly AuditoriaService _auditoria;

    public SeguridadController(IConfiguration config, AuditoriaService auditoria)
    {
        _config = config;
        _auditoria = auditoria;
    }

    private string ConnStr => _config.GetConnectionString("DefaultConnection")!;

    public record ConfigurarPinRequest(string Pin);
    public record ValidarPinRequest(string Pin, string Motivo);

    [HttpPost("pin-supervisor")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> ConfigurarPin([FromBody] ConfigurarPinRequest req)
    {
        var pin = (req.Pin ?? string.Empty).Trim();
        if (pin.Length < 4 || pin.Length > 10 || !pin.All(char.IsDigit))
            return BadRequest(new { error = "El PIN debe tener entre 4 y 10 dígitos numéricos." });

        var uidStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(uidStr, out var uid))
            return Unauthorized();

        var hash = BCrypt.Net.BCrypt.HashPassword(pin);
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "UPDATE public.usuarios SET pin_supervisor_hash = @h WHERE id = @id;", conn);
        cmd.Parameters.AddWithValue("h", hash);
        cmd.Parameters.AddWithValue("id", uid);
        await cmd.ExecuteNonQueryAsync();

        await _auditoria.RegistrarAsync(uid, User.Identity?.Name ?? "ADMIN", "CONFIGURAR_PIN", "USUARIOS", uid.ToString());
        return Ok(new { mensaje = "PIN de supervisor configurado correctamente." });
    }

    [HttpPost("autorizar-supervisor")]
    public async Task<IActionResult> AutorizarSupervisor([FromBody] ValidarPinRequest req)
    {
        var pin = (req.Pin ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(pin))
            return BadRequest(new { error = "Ingresá el PIN de supervisor." });

        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            SELECT id, username, pin_supervisor_hash
            FROM public.usuarios
            WHERE activo = TRUE AND UPPER(rol) = 'ADMIN' AND pin_supervisor_hash IS NOT NULL;", conn);

        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var supId = r.GetInt64(0);
            var supUser = r.GetString(1);
            var hash = r.GetString(2);

            if (BCrypt.Net.BCrypt.Verify(pin, hash))
            {
                await _auditoria.RegistrarAsync(
                    supId, supUser, "AUTORIZACION_SUPERVISOR", "OPERACION_POS",
                    detalle: $"Autorizado a {User.Identity?.Name}: {req.Motivo}");
                return Ok(new { autorizado = true, supervisor = supUser });
            }
        }

        return Unauthorized(new { autorizado = false, error = "PIN de supervisor inválido." });
    }

    [HttpPost("desbloquear/{usuarioId:long}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> DesbloquearUsuario(long usuarioId)
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            UPDATE public.usuarios
            SET intentos_fallidos = 0, bloqueado_hasta = NULL
            WHERE id = @id;", conn);
        cmd.Parameters.AddWithValue("id", usuarioId);
        var filas = await cmd.ExecuteNonQueryAsync();
        if (filas == 0) return NotFound(new { error = "Usuario no encontrado." });

        await _auditoria.RegistrarAsync(null, User.Identity?.Name ?? "ADMIN", "DESBLOQUEAR_USUARIO", "USUARIOS", usuarioId.ToString());
        return Ok(new { mensaje = "Usuario desbloqueado." });
    }
}
