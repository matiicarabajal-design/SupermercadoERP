using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupermercadoERP.Application.Reportes;

namespace SupermercadoERP.Api.Controllers;

[Authorize(Roles = "ADMIN")]
[ApiController]
[Route("api/v1/[controller]")]
public class ReportesController : ControllerBase
{
    private readonly IReporteRepository _repository;

    public ReportesController(IReporteRepository repository)
    {
        _repository = repository;
    }

    [HttpGet("ventas-diarias")]
    public async Task<IActionResult> ObtenerVentasDiarias([FromQuery] string? fecha = null)
    {
        DateOnly fechaConsulta;
        if (string.IsNullOrWhiteSpace(fecha))
        {
            fechaConsulta = DateOnly.FromDateTime(DateTime.Now);
        }
        else if (!DateOnly.TryParse(fecha, out fechaConsulta))
        {
            return BadRequest("Formato de fecha inválido. Usá YYYY-MM-DD.");
        }

        var resumen = await _repository.ObtenerResumenDiarioAsync(fechaConsulta);
        return Ok(resumen);
    }

    [HttpGet("stock-bajo")]
    public async Task<IActionResult> ObtenerStockBajo(
        [FromQuery] long sucursalId = 1,
        [FromQuery] bool incluirSinMinimo = false)
    {
        var lista = await _repository.ObtenerStockBajoAsync(sucursalId, incluirSinMinimo);
        return Ok(lista);
    }
}
