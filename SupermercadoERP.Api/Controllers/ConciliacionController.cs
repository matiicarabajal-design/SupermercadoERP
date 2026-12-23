using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace SupermercadoERP.Api.Controllers;

[ApiController]
[Route("api/v1/conciliaciones")]
[Authorize(Roles = "ADMIN")]
public class ConciliacionController : ControllerBase
{
    private readonly IConfiguration _config;
    public ConciliacionController(IConfiguration config) => _config = config;
    private string ConnStr => _config.GetConnectionString("DefaultConnection")!;

    public record RegistrarConciliacionRequest(
        DateOnly Fecha, string MedioPago, string? LoteTerminal,
        decimal MontoSistema, decimal MontoLiquidado, string? Observaciones);

    [HttpPost]
    public async Task<IActionResult> Registrar([FromBody] RegistrarConciliacionRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.MedioPago))
            return BadRequest(new { error = "MedioPago es obligatorio." });

        var diff = req.MontoLiquidado - req.MontoSistema;
        var estado = diff == 0m ? "CONCILIADO" : "CON_DIFERENCIA";

        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            INSERT INTO public.conciliaciones_pago
                (fecha, medio_pago, lote_terminal, monto_sistema, monto_liquidado, estado, observaciones, usuario_nombre)
            VALUES
                (@f, @mp, @lote, @ms, @ml, @est, @obs, @usr)
            RETURNING id, diferencia;", conn);

        cmd.Parameters.AddWithValue("f", req.Fecha.ToDateTime(TimeOnly.MinValue));
        cmd.Parameters.AddWithValue("mp", req.MedioPago.Trim().ToUpperInvariant());
        cmd.Parameters.AddWithValue("lote", (object?)req.LoteTerminal ?? DBNull.Value);
        cmd.Parameters.AddWithValue("ms", req.MontoSistema);
        cmd.Parameters.AddWithValue("ml", req.MontoLiquidado);
        cmd.Parameters.AddWithValue("est", estado);
        cmd.Parameters.AddWithValue("obs", (object?)req.Observaciones ?? DBNull.Value);
        cmd.Parameters.AddWithValue("usr", User.Identity?.Name ?? "ADMIN");

        await using var r = await cmd.ExecuteReaderAsync();
        await r.ReadAsync();
        return Ok(new { id = r.GetInt64(0), diferencia = r.GetDecimal(1), estado });
    }

    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] int limite = 50)
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            SELECT id, fecha, medio_pago, lote_terminal, monto_sistema, monto_liquidado, diferencia, estado, observaciones, usuario_nombre
            FROM public.conciliaciones_pago
            ORDER BY fecha DESC, id DESC
            LIMIT @lim;", conn);
        cmd.Parameters.AddWithValue("lim", Math.Clamp(limite, 1, 200));

        var lista = new List<object>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            lista.Add(new
            {
                id = r.GetInt64(0),
                fecha = DateOnly.FromDateTime(r.GetDateTime(1)),
                medioPago = r.GetString(2),
                loteTerminal = r.IsDBNull(3) ? "" : r.GetString(3),
                montoSistema = r.GetDecimal(4),
                montoLiquidado = r.GetDecimal(5),
                diferencia = r.GetDecimal(6),
                estado = r.GetString(7),
                observaciones = r.IsDBNull(8) ? "" : r.GetString(8),
                usuario = r.GetString(9)
            });
        }
        return Ok(lista);
    }
}
