using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupermercadoERP.Application.Ventas;

namespace SupermercadoERP.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class VentasController : ControllerBase
{
    private readonly IVentaRepository _repository;

    public VentasController(IVentaRepository repository)
    {
        _repository = repository;
    }

    private long? ObtenerUsuarioIdDesdeToken()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        return long.TryParse(raw, out var id) ? id : null;
    }

    [HttpGet]
    public async Task<IActionResult> ObtenerRecientes([FromQuery] int limite = 50)
    {
        var ventas = await _repository.ObtenerRecientesAsync(limite);
        return Ok(ventas);
    }

    [HttpPost]
    public async Task<IActionResult> RegistrarVenta([FromBody] RegistrarVentaDto dto)
    {
        var usuarioId = ObtenerUsuarioIdDesdeToken();
        if (usuarioId is null)
            return Unauthorized(new { mensaje = "Token inválido: no contiene usuarioId." });

        if (dto.Items.Count == 0)
            return BadRequest("La venta debe tener al menos un producto.");

        if (dto.Items.Any(i => i.Cantidad <= 0 || i.PrecioUnitario < 0 || i.Descuento < 0 || i.Descuento > (i.Cantidad * i.PrecioUnitario)))
            return BadRequest("Todos los ítems deben tener cantidad > 0, precio válido y descuento entre 0 y su importe bruto.");

        if (dto.Descuento < 0)
            return BadRequest("El descuento general no puede ser negativo.");

        var subtotal = dto.Items.Sum(i => (i.Cantidad * i.PrecioUnitario) - i.Descuento);
        var total = subtotal - dto.Descuento;

        if (total < 0)
            return BadRequest("El descuento no puede superar el subtotal.");

        if (dto.Pagos.Any(p => p.Monto <= 0))
            return BadRequest("Todos los pagos deben tener un monto mayor a cero.");

        var totalPagado = dto.Pagos.Sum(p => p.Monto);
        if (totalPagado < total)
            return BadRequest($"El monto pagado ({totalPagado}) es menor al total de la venta ({total}).");

        var montoFiado = dto.Pagos.Where(p => p.MedioPagoId == 6).Sum(p => p.Monto);
        if (montoFiado > total)
            return BadRequest("El monto en Cuenta Corriente no puede superar el total de la venta.");
        if (montoFiado > 0 && (!dto.ClienteId.HasValue || dto.ClienteId <= 0))
            return BadRequest("Seleccioná un cliente para registrar una venta en Cuenta Corriente.");

        var dtoConUsuario = dto with { UsuarioId = usuarioId.Value };
        try
        {
            var id = await _repository.RegistrarVentaAsync(dtoConUsuario);
            return StatusCode(StatusCodes.Status201Created, new { id, subtotal, total });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { mensaje = ex.Message });
        }
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> ObtenerPorId(long id)
    {
        var venta = await _repository.ObtenerPorIdAsync(id);
        if (venta is null)
            return NotFound(new { mensaje = $"No existe una venta con ID {id}." });

        return Ok(venta);
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPost("{id:long}/anular")]
    public async Task<IActionResult> Anular(long id, [FromBody] AnularVentaRequestDto? dto = null)
    {
        var usuarioId = ObtenerUsuarioIdDesdeToken();
        if (usuarioId is null)
            return Unauthorized(new { mensaje = "Token inválido: no contiene usuarioId." });

        try
        {
            var anulada = await _repository.AnularVentaAsync(id, usuarioId.Value, dto?.Motivo);
            if (!anulada)
                return NotFound(new { mensaje = $"No existe una venta completada con ID {id} (o ya está anulada)." });

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { mensaje = ex.Message });
        }
    }

    [HttpGet("{id:long}/devoluciones")]
    public async Task<IActionResult> ObtenerDevoluciones(long id)
    {
        var lista = await _repository.ObtenerDevolucionesPorVentaAsync(id);
        return Ok(lista);
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPost("{id:long}/devoluciones")]
    public async Task<IActionResult> RegistrarDevolucion(long id, [FromBody] RegistrarDevolucionDto dto)
    {
        var usuarioId = ObtenerUsuarioIdDesdeToken();
        if (usuarioId is null)
            return Unauthorized(new { mensaje = "Token inválido: no contiene usuarioId." });

        var dtoFinal = dto with { VentaId = id, UsuarioId = usuarioId.Value };
        try
        {
            var res = await _repository.RegistrarDevolucionAsync(dtoFinal);
            return StatusCode(StatusCodes.Status201Created, res);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { mensaje = ex.Message });
        }
    }
}
