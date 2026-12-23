using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupermercadoERP.Application.Stock;

namespace SupermercadoERP.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class StockController : ControllerBase
{
    private static readonly HashSet<string> TiposValidos =
        ["VENTA", "COMPRA", "AJUSTE", "MERMA", "DEVOLUCION"];

    private readonly IStockRepository _repository;

    public StockController(IStockRepository repository)
    {
        _repository = repository;
    }

    [HttpGet("{sucursalId:long}/{productoId:long}")]
    public async Task<IActionResult> ObtenerStock(long sucursalId, long productoId)
    {
        var stock = await _repository.ObtenerStockAsync(sucursalId, productoId);
        if (stock is null)
            return NotFound(new { mensaje = $"No hay registro de stock para sucursal {sucursalId} y producto {productoId}." });

        return Ok(stock);
    }

    [HttpGet("movimientos/producto/{productoId:long}")]
    public async Task<IActionResult> ObtenerMovimientos(long productoId)
    {
        var movimientos = await _repository.ObtenerMovimientosPorProductoAsync(productoId);
        return Ok(movimientos);
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPost("movimientos")]
    public async Task<IActionResult> RegistrarMovimiento([FromBody] RegistrarMovimientoStockDto dto)
    {
        var tipo = dto.Tipo.Trim().ToUpperInvariant();
        if (!TiposValidos.Contains(tipo))
            return BadRequest($"Tipo inválido. Valores permitidos: {string.Join(", ", TiposValidos)}.");

        if (dto.Cantidad == 0)
            return BadRequest("La cantidad no puede ser cero.");

        var dtoNormalizado = dto with { Tipo = tipo };
        var id = await _repository.RegistrarMovimientoAsync(dtoNormalizado);

        return CreatedAtAction(nameof(ObtenerMovimientos), new { productoId = dto.ProductoId }, new { id });
    }
}
