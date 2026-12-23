using System.Globalization;
using System.Text;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupermercadoERP.Application.Productos;

namespace SupermercadoERP.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class ProductosController : ControllerBase
{
    private readonly IProductoRepository _repository;

    public ProductosController(IProductoRepository repository)
    {
        _repository = repository;
    }

    private long? ObtenerUsuarioIdDesdeToken()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        return long.TryParse(raw, out var id) ? id : null;
    }

    private static string? ValidarAjuste(AjustePreciosRequestDto dto)
    {
        var alcance = (dto.Alcance ?? "").Trim().ToUpperInvariant();
        if (alcance != "TODOS" && alcance != "CATEGORIA" && alcance != "PROVEEDOR")
            return "Alcance inválido. Valores permitidos: TODOS, CATEGORIA, PROVEEDOR.";

        if (alcance == "CATEGORIA" && (!dto.CategoriaId.HasValue || dto.CategoriaId <= 0))
            return "Seleccioná una categoría válida.";

        if (alcance == "PROVEEDOR" && (!dto.ProveedorId.HasValue || dto.ProveedorId <= 0))
            return "Seleccioná un proveedor válido.";

        if (dto.Porcentaje == 0 || dto.Porcentaje <= -100 || dto.Porcentaje > 1000)
            return "El porcentaje debe ser distinto de 0, mayor a -100 y menor o igual a 1000.";

        if (dto.Redondeo < 0)
            return "El redondeo no puede ser negativo.";

        return null;
    }

    [HttpGet]
    public async Task<IActionResult> ObtenerTodos()
    {
        var productos = await _repository.ObtenerTodosAsync();
        return Ok(productos);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> ObtenerPorId(long id)
    {
        var producto = await _repository.ObtenerPorIdAsync(id);
        if (producto is null)
            return NotFound(new { mensaje = $"No existe un producto con ID {id}." });

        return Ok(producto);
    }

    [HttpGet("codigo/{codigoBarras}")]
    public async Task<IActionResult> ObtenerPorCodigoBarras(string codigoBarras)
    {
        var producto = await _repository.ObtenerPorCodigoBarrasAsync(codigoBarras);
        if (producto is null)
            return NotFound(new { mensaje = $"No existe un producto con código de barras {codigoBarras}." });

        return Ok(producto);
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] CrearProductoDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.CodigoBarras) || string.IsNullOrWhiteSpace(dto.Descripcion))
            return BadRequest("Código de barras y descripción son obligatorios.");

        if (dto.PrecioVenta <= 0)
            return BadRequest("El precio de venta debe ser mayor a cero.");

        if (dto.StockMinimo < 0)
            return BadRequest("El stock mínimo no puede ser negativo.");

        var id = await _repository.CrearAsync(dto);
        return CreatedAtAction(nameof(ObtenerTodos), new { id }, new { id });
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Actualizar(long id, [FromBody] ActualizarProductoDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.CodigoBarras) || string.IsNullOrWhiteSpace(dto.Descripcion))
            return BadRequest("Código de barras y descripción son obligatorios.");

        if (dto.PrecioVenta <= 0)
            return BadRequest("El precio de venta debe ser mayor a cero.");

        if (dto.StockMinimo < 0)
            return BadRequest("El stock mínimo no puede ser negativo.");

        var actualizado = await _repository.ActualizarAsync(id, dto);
        if (!actualizado)
            return NotFound(new { mensaje = $"No existe un producto con ID {id}." });

        return NoContent();
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPut("{id:long}/stock-minimo")]
    public async Task<IActionResult> ActualizarStockMinimo(long id, [FromBody] ActualizarStockMinimoDto dto)
    {
        if (dto.StockMinimo < 0)
            return BadRequest(new { mensaje = "El stock mínimo no puede ser negativo." });

        var actualizado = await _repository.ActualizarStockMinimoAsync(id, dto.StockMinimo);
        if (!actualizado)
            return NotFound(new { mensaje = $"No existe un producto con ID {id}." });

        return NoContent();
    }

    [Authorize(Roles = "ADMIN")]
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Eliminar(long id)
    {
        var eliminado = await _repository.EliminarAsync(id);
        if (!eliminado)
            return NotFound(new { mensaje = $"No existe un producto con ID {id}." });

        return NoContent();
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPost("ajustar-precios/preview")]
    public async Task<IActionResult> PreviewAjustePrecios([FromBody] AjustePreciosRequestDto dto)
    {
        var error = ValidarAjuste(dto);
        if (error is not null)
            return BadRequest(new { mensaje = error });

        var preview = await _repository.PreviewAjustePreciosAsync(dto);
        return Ok(preview);
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPost("ajustar-precios")]
    public async Task<IActionResult> AjustarPrecios([FromBody] AjustePreciosRequestDto dto)
    {
        var usuarioId = ObtenerUsuarioIdDesdeToken();
        if (usuarioId is null)
            return Unauthorized(new { mensaje = "Token inválido: no contiene usuarioId." });

        var error = ValidarAjuste(dto);
        if (error is not null)
            return BadRequest(new { mensaje = error });

        try
        {
            var resultado = await _repository.AjustarPreciosAsync(usuarioId.Value, dto);
            return Ok(resultado);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
    }

    [Authorize(Roles = "ADMIN")]
    [HttpGet("ajustar-precios/historial")]
    public async Task<IActionResult> ObtenerHistorialAjustes([FromQuery] int limite = 30)
    {
        var historial = await _repository.ObtenerHistorialAjustesAsync(limite);
        return Ok(historial);
    }

    [Authorize(Roles = "ADMIN")]
    [HttpGet("exportar-csv")]
    public async Task<IActionResult> ExportarCsv([FromQuery] long sucursalId = 1)
    {
        var filas = await _repository.ObtenerParaExportarCsvAsync(sucursalId);
        var sb = new StringBuilder();
        sb.AppendLine("codigo_barras;descripcion;categoria;unidad_medida;precio_costo;precio_venta;iva_porcentaje;stock_minimo;stock_actual;activo");

        static string Esc(string s) => $"\"{s.Replace("\"", "\"\"")}\"";
        static string Num(decimal d, string fmt) => d.ToString(fmt, CultureInfo.InvariantCulture);

        foreach (var p in filas)
        {
            sb.AppendLine(string.Join(";",
                Esc(p.CodigoBarras),
                Esc(p.Descripcion),
                Esc(p.Categoria),
                p.UnidadMedida,
                Num(p.PrecioCosto, "0.00"),
                Num(p.PrecioVenta, "0.00"),
                Num(p.IvaPorcentaje, "0.00"),
                Num(p.StockMinimo, "0.###"),
                Num(p.StockActual, "0.###"),
                p.Activo ? "SI" : "NO"));
        }

        var bom = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var bytes = new byte[bom.Length + body.Length];
        Buffer.BlockCopy(bom, 0, bytes, 0, bom.Length);
        Buffer.BlockCopy(body, 0, bytes, bom.Length, body.Length);

        var nombre = $"productos_{DateTime.Now:yyyyMMdd_HHmm}.csv";
        return File(bytes, "text/csv; charset=utf-8", nombre);
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPost("importar-csv/preview")]
    public async Task<IActionResult> PreviewImportarCsv([FromBody] ImportarProductosCsvRequestDto dto)
    {
        try
        {
            var res = await _repository.PreviewImportarCsvAsync(dto);
            return Ok(res);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPost("importar-csv")]
    public async Task<IActionResult> ImportarCsv([FromBody] ImportarProductosCsvRequestDto dto)
    {
        var usuarioId = ObtenerUsuarioIdDesdeToken();
        if (usuarioId is null)
            return Unauthorized(new { mensaje = "Token inválido: no contiene usuarioId." });

        try
        {
            var res = await _repository.ImportarCsvAsync(usuarioId.Value, dto);
            return Ok(res);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
    }
}
