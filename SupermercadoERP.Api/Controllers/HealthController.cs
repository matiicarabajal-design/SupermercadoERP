using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace SupermercadoERP.Api.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
public class HealthController : ControllerBase
{
    private readonly string _connectionString;

    public HealthController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
                            ?? throw new InvalidOperationException("No se encontró DefaultConnection.");
    }

    [HttpGet]
    public async Task<IActionResult> Check()
    {
        try
        {
            await using var conn = new NpgsqlConnection(_connectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand("SELECT 1", conn);
            var result = await cmd.ExecuteScalarAsync();

            return Ok(new { status = "OK", database = "connected", result });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { status = "ERROR", message = ex.Message });
        }
    }
}