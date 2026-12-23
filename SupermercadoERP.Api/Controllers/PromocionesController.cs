using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace SupermercadoERP.Api.Controllers;

[ApiController]
[Route("api/v1/promociones")]
[Authorize]
public class PromocionesController : ControllerBase
{
    private readonly IConfiguration _config;
    public PromocionesController(IConfiguration config) => _config = config;
    private string ConnStr => _config.GetConnectionString("DefaultConnection")!;

    public record ListaPrecioRequest(string Nombre, decimal AjustePorcentaje, bool EsDefault = false);
    public record PromocionRequest(string Nombre, string Tipo, long? ProductoId, long? CategoriaId,
        decimal CantidadMinima, int? LlevaN, int? PagaM, decimal DescuentoPorcentaje,
        DateOnly? VigenteDesde, DateOnly? VigenteHasta);

    [HttpGet("listas")]
    public async Task<IActionResult> ListarListasPrecios()
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "SELECT id, nombre, ajuste_porcentaje, es_default, activa FROM public.listas_precios WHERE activa = TRUE ORDER BY es_default DESC, nombre;", conn);
        var res = new List<object>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            res.Add(new { id = r.GetInt64(0), nombre = r.GetString(1), ajustePorcentaje = r.GetDecimal(2), esDefault = r.GetBoolean(3), activa = r.GetBoolean(4) });
        return Ok(res);
    }

    [HttpPost("listas")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> CrearListaPrecio([FromBody] ListaPrecioRequest req)
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            INSERT INTO public.listas_precios (nombre, ajuste_porcentaje, es_default)
            VALUES (@n, @a, @d) RETURNING id;", conn);
        cmd.Parameters.AddWithValue("n", req.Nombre.Trim());
        cmd.Parameters.AddWithValue("a", req.AjustePorcentaje);
        cmd.Parameters.AddWithValue("d", req.EsDefault);
        var id = Convert.ToInt64(await cmd.ExecuteScalarAsync());
        return Ok(new { id, req.Nombre, req.AjustePorcentaje });
    }

    [HttpGet]
    public async Task<IActionResult> ListarPromociones()
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            SELECT id, nombre, tipo, producto_id, categoria_id, cantidad_minima,
                   lleva_n, paga_m, descuento_porcentaje, vigente_desde, vigente_hasta, activa
            FROM public.promociones
            WHERE activa = TRUE
            ORDER BY id DESC;", conn);
        var res = new List<object>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            res.Add(new
            {
                id = r.GetInt64(0),
                nombre = r.GetString(1),
                tipo = r.GetString(2),
                productoId = r.IsDBNull(3) ? (long?)null : r.GetInt64(3),
                categoriaId = r.IsDBNull(4) ? (long?)null : r.GetInt64(4),
                cantidadMinima = r.GetDecimal(5),
                llevaN = r.IsDBNull(6) ? (int?)null : r.GetInt32(6),
                pagaM = r.IsDBNull(7) ? (int?)null : r.GetInt32(7),
                descuentoPorcentaje = r.GetDecimal(8),
                vigenteDesde = r.IsDBNull(9) ? (DateOnly?)null : DateOnly.FromDateTime(r.GetDateTime(9)),
                vigenteHasta = r.IsDBNull(10) ? (DateOnly?)null : DateOnly.FromDateTime(r.GetDateTime(10)),
                activa = r.GetBoolean(11)
            });
        }
        return Ok(res);
    }

    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> CrearPromocion([FromBody] PromocionRequest req)
    {
        await using var conn = new NpgsqlConnection(ConnStr);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            INSERT INTO public.promociones (nombre, tipo, producto_id, categoria_id, cantidad_minima, lleva_n, paga_m, descuento_porcentaje, vigente_desde, vigente_hasta)
            VALUES (@n, @t, @pid, @cid, @cmin, @ln, @pm, @dp, @vd, @vh) RETURNING id;", conn);
        cmd.Parameters.AddWithValue("n", req.Nombre.Trim());
        cmd.Parameters.AddWithValue("t", req.Tipo);
        cmd.Parameters.AddWithValue("pid", (object?)req.ProductoId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("cid", (object?)req.CategoriaId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("cmin", req.CantidadMinima);
        cmd.Parameters.AddWithValue("ln", (object?)req.LlevaN ?? DBNull.Value);
        cmd.Parameters.AddWithValue("pm", (object?)req.PagaM ?? DBNull.Value);
        cmd.Parameters.AddWithValue("dp", req.DescuentoPorcentaje);
        cmd.Parameters.AddWithValue("vd", req.VigenteDesde.HasValue ? req.VigenteDesde.Value.ToDateTime(TimeOnly.MinValue) : DBNull.Value);
        cmd.Parameters.AddWithValue("vh", req.VigenteHasta.HasValue ? req.VigenteHasta.Value.ToDateTime(TimeOnly.MinValue) : DBNull.Value);
        var id = Convert.ToInt64(await cmd.ExecuteScalarAsync());
        return Ok(new { id, req.Nombre });
    }
}
