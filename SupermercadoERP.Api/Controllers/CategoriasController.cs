using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupermercadoERP.Application.Categorias;

namespace SupermercadoERP.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class CategoriasController : ControllerBase
{
    private readonly ICategoriaRepository _repository;

    public CategoriasController(ICategoriaRepository repository)
    {
        _repository = repository;
    }

    [HttpGet]
    public async Task<IActionResult> ObtenerTodas()
    {
        var categorias = await _repository.ObtenerTodasAsync();
        return Ok(categorias);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> ObtenerPorId(long id)
    {
        var categoria = await _repository.ObtenerPorIdAsync(id);
        if (categoria is null)
            return NotFound(new { mensaje = $"No existe una categoría con ID {id}." });

        return Ok(categoria);
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] CrearCategoriaDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nombre))
            return BadRequest("El nombre es obligatorio.");

        var id = await _repository.CrearAsync(dto);
        return CreatedAtAction(nameof(ObtenerPorId), new { id }, new { id });
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Actualizar(long id, [FromBody] ActualizarCategoriaDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nombre))
            return BadRequest("El nombre es obligatorio.");

        var actualizado = await _repository.ActualizarAsync(id, dto);
        if (!actualizado)
            return NotFound(new { mensaje = $"No existe una categoría con ID {id}." });

        return NoContent();
    }

    [Authorize(Roles = "ADMIN")]
    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Eliminar(long id)
    {
        var eliminado = await _repository.EliminarAsync(id);
        if (!eliminado)
            return NotFound(new { mensaje = $"No existe una categoría con ID {id}." });

        return NoContent();
    }
}
