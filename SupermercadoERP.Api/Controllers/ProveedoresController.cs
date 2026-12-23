using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupermercadoERP.Application.Proveedores;

namespace SupermercadoERP.Api.Controllers;

[Authorize(Roles = "ADMIN")]
[ApiController]
[Route("api/v1/[controller]")]
public class ProveedoresController : ControllerBase
{
    private readonly IProveedorRepository _repository;

    public ProveedoresController(IProveedorRepository repository)
    {
        _repository = repository;
    }

    [HttpGet]
    public async Task<IActionResult> ObtenerTodos()
    {
        var lista = await _repository.ObtenerTodosAsync();
        return Ok(lista);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> ObtenerPorId(long id)
    {
        var prov = await _repository.ObtenerPorIdAsync(id);
        if (prov is null)
            return NotFound(new { mensaje = $"No existe un proveedor con ID {id}." });

        return Ok(prov);
    }

    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] CrearProveedorDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.RazonSocial))
            return BadRequest("La razón social es obligatoria.");

        var id = await _repository.CrearAsync(dto);
        return CreatedAtAction(nameof(ObtenerPorId), new { id }, new { id });
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Actualizar(long id, [FromBody] ActualizarProveedorDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.RazonSocial))
            return BadRequest("La razón social es obligatoria.");

        var actualizado = await _repository.ActualizarAsync(id, dto);
        if (!actualizado)
            return NotFound(new { mensaje = $"No existe un proveedor con ID {id}." });

        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Eliminar(long id)
    {
        var eliminado = await _repository.EliminarAsync(id);
        if (!eliminado)
            return NotFound(new { mensaje = $"No existe un proveedor con ID {id}." });

        return NoContent();
    }
}
