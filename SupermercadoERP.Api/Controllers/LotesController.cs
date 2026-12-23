using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace SupermercadoERP.Api.Controllers;

[ApiController]
[Route("api/v1/lotes")]
[Authorize]
public class LotesController : ControllerBase
{
    private readonly IConfiguration _config;
    public LotesController(IConfiguration config) => _config = config;
    private string ConnStr => _config.GetConnectionString("DefaultConnection")!;

    public record CrearLoteRequest(
        long ProductoId, string NumeroLote, DateOnly FechaVencimiento,
        decimal CantidadActual, string? Observaciones);

    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Crear([FromBody] CrearLoteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.NumeroLote) || req.CantidadActual < 0)
            return BadRequest(new { error = "Número de lote y cantidad válida son obligatorios." });

        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            INSERT INTO public.lotes_productos (producto_id, numero_lote, fecha_vencimiento, cantidad_actual, observaciones)
            VALUES (@pid, @lote, @vto, @cant, @obs) RETURNING id;", conn);
        cmd.Parameters.AddWithValue("pid", req.ProductoId);
        cmd.Parameters.AddWithValue("lote", req.NumeroLote.Trim());
        cmd.Parameters.AddWithValue("vto", req.FechaVencimiento.ToDateTime(TimeOnly.MinValue));
        cmd.Parameters.AddWithValue("cant", req.CantidadActual);
        cmd.Parameters.AddWithValue("obs", (object?)req.Observaciones ?? DBNull.Value);

        var id = Convert.ToInt64(await cmd.ExecuteScalarAsync());
        return Ok(new { id, req.NumeroLote, req.FechaVencimiento });
    }

    [HttpGet("por-vencer")]
    public async Task<IActionResult> PorVencer([FromQuery] int dias = 30)
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            SELECT l.id, l.producto_id, p.descripcion, l.numero_lote, l.fecha_vencimiento,
                   l.cantidad_actual, (l.fecha_vencimiento - CURRENT_DATE) AS dias_restantes
            FROM public.lotes_productos l
            JOIN public.productos p ON p.id = l.producto_id
            WHERE l.activo = TRUE
              AND l.cantidad_actual > 0
              AND l.fecha_vencimiento <= CURRENT_DATE + (@dias * INTERVAL '1 day')
            ORDER BY l.fecha_vencimiento ASC;", conn);
        cmd.Parameters.AddWithValue("dias", Math.Clamp(dias, 1, 365));

        var lista = new List<object>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            var diasRest = r.GetInt32(6);
            lista.Add(new
            {
                id = r.GetInt64(0),
                productoId = r.GetInt64(1),
                producto = r.GetString(2),
                numeroLote = r.GetString(3),
                fechaVencimiento = DateOnly.FromDateTime(r.GetDateTime(4)),
                cantidadActual = r.GetDecimal(5),
                diasRestantes = diasRest,
                vencido = diasRest < 0
            });
        }
        return Ok(lista);
    }
}
