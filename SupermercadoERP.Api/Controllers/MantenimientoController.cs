using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using SupermercadoERP.Api.Services;

namespace SupermercadoERP.Api.Controllers;

[ApiController]
[Route("api/v1/mantenimiento")]
[Authorize(Roles = "ADMIN")]
public class MantenimientoController : ControllerBase
{
    private readonly IConfiguration _config;
    private readonly BackupService _backups;

    public MantenimientoController(IConfiguration config, BackupService backups)
    {
        _config = config;
        _backups = backups;
    }

    private string ConnStr => _config.GetConnectionString("DefaultConnection")!;

    [HttpGet("backups")]
    public IActionResult ListarBackups() => Ok(new
    {
        carpeta = _backups.CarpetaBackups,
        archivos = _backups.ListarBackups()
    });

    [HttpPost("backup")]
    public async Task<IActionResult> CrearBackup()
    {
        var (ok, archivo, msg) = await _backups.EjecutarBackupAsync();
        if (!ok) return BadRequest(new { error = msg });
        return Ok(new { archivo, mensaje = msg });
    }

    [HttpPost("backups/{nombre}/verificar")]
    public IActionResult VerificarBackup(string nombre)
    {
        var (valido, detalle) = _backups.VerificarBackup(nombre);
        return Ok(new { valido, detalle });
    }

    [HttpGet("diagnostico")]
    public async Task<IActionResult> Diagnostico()
    {
        string pgVersion = "desconocida";
        long totalVentas = 0, totalProductos = 0;

        await using (var conn = new NpgsqlConnection(ConnStr))
        {
            await conn.OpenAsync();
            await using (var cmd = new NpgsqlCommand("SELECT version();", conn))
                pgVersion = (await cmd.ExecuteScalarAsync())?.ToString() ?? "desconocida";

            await using (var cmd = new NpgsqlCommand("SELECT COUNT(*) FROM public.ventas;", conn))
                totalVentas = Convert.ToInt64(await cmd.ExecuteScalarAsync());

            await using (var cmd = new NpgsqlCommand("SELECT COUNT(*) FROM public.productos;", conn))
                totalProductos = Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }

        return Ok(new
        {
            fechaServidor = DateTimeOffset.Now,
            sistemaOperativo = Environment.OSVersion.ToString(),
            dotnetVersion = Environment.Version.ToString(),
            postgresVersion = pgVersion,
            totalVentas,
            totalProductos,
            carpetaBackups = _backups.CarpetaBackups,
            cantidadBackups = _backups.ListarBackups().Count,
            carpetaLogs = FileLogService.CarpetaLogs,
            ultimosLogs = FileLogService.LeerUltimasLineas(40)
        });
    }
}
