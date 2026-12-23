using System.Diagnostics;
using Npgsql;

namespace SupermercadoERP.Api.Services;

public record BackupArchivoInfo(string Nombre, long TamanoBytes, DateTime FechaUtc);

public class BackupService
{
    private readonly IConfiguration _config;
    private readonly string _carpetaBackups;

    public BackupService(IConfiguration config)
    {
        _config = config;
        _carpetaBackups = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SupermercadoERP", "backups");
        Directory.CreateDirectory(_carpetaBackups);
    }

    public string CarpetaBackups => _carpetaBackups;

    public List<BackupArchivoInfo> ListarBackups()
    {
        if (!Directory.Exists(_carpetaBackups))
            return new();

        return Directory.GetFiles(_carpetaBackups, "backup_*.sql")
            .Select(f => new FileInfo(f))
            .OrderByDescending(fi => fi.CreationTimeUtc)
            .Select(fi => new BackupArchivoInfo(fi.Name, fi.Length, fi.CreationTimeUtc))
            .ToList();
    }

    public async Task<(bool Ok, string Archivo, string Mensaje)> EjecutarBackupAsync(int retenerUltimos = 14)
    {
        var connStr = _config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Falta DefaultConnection.");
        var csb = new NpgsqlConnectionStringBuilder(connStr);

        var pgDump = ResolverPgDump();
        var nombre = $"backup_{DateTime.Now:yyyyMMdd_HHmmss}.sql";
        var rutaSalida = Path.Combine(_carpetaBackups, nombre);

        var psi = new ProcessStartInfo
        {
            FileName = pgDump,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("-h"); psi.ArgumentList.Add(csb.Host ?? "localhost");
        psi.ArgumentList.Add("-p"); psi.ArgumentList.Add(csb.Port.ToString());
        psi.ArgumentList.Add("-U"); psi.ArgumentList.Add(csb.Username ?? "postgres");
        psi.ArgumentList.Add("-d"); psi.ArgumentList.Add(csb.Database ?? "supermercado_erp");
        psi.ArgumentList.Add("--no-owner");
        psi.ArgumentList.Add("--no-privileges");
        psi.ArgumentList.Add("-f"); psi.ArgumentList.Add(rutaSalida);

        if (!string.IsNullOrEmpty(csb.Password))
            psi.Environment["PGPASSWORD"] = csb.Password;

        try
        {
            using var proc = Process.Start(psi);
            if (proc is null)
                return (false, "", "No se pudo iniciar pg_dump.");

            var err = await proc.StandardError.ReadToEndAsync();
            await proc.WaitForExitAsync();

            if (proc.ExitCode != 0 || !File.Exists(rutaSalida))
                return (false, "", $"pg_dump falló ({proc.ExitCode}): {err.Trim()}");

            RotarBackups(retenerUltimos);
            var tamanoKb = new FileInfo(rutaSalida).Length / 1024.0;
            return (true, nombre, $"Backup generado ({tamanoKb:N1} KB) en {rutaSalida}");
        }
        catch (Exception ex)
        {
            return (false, "", $"Error al ejecutar pg_dump ({pgDump}): {ex.Message}");
        }
    }

    public (bool Valido, string Detalle) VerificarBackup(string nombreArchivo)
    {
        var seguro = Path.GetFileName(nombreArchivo);
        var ruta = Path.Combine(_carpetaBackups, seguro);
        if (!File.Exists(ruta))
            return (false, "El archivo de backup no existe.");

        var info = new FileInfo(ruta);
        if (info.Length < 100)
            return (false, "El archivo está vacío o incompleto.");

        var primerasLineas = File.ReadLines(ruta).Take(20).ToList();
        var tieneCabecera = primerasLineas.Any(l => l.Contains("PostgreSQL database dump", StringComparison.OrdinalIgnoreCase));
        return tieneCabecera
            ? (true, $"Archivo válido ({info.Length / 1024.0:N1} KB, cabecera PostgreSQL verificada).")
            : (false, "No se detectó la cabecera estándar de PostgreSQL dump.");
    }

    private void RotarBackups(int retenerUltimos)
    {
        var archivos = Directory.GetFiles(_carpetaBackups, "backup_*.sql")
            .Select(f => new FileInfo(f))
            .OrderByDescending(fi => fi.CreationTimeUtc)
            .Skip(Math.Max(1, retenerUltimos));

        foreach (var viejo in archivos)
        {
            try { viejo.Delete(); } catch { }
        }
    }

    private static string ResolverPgDump()
    {
        var portableWin = Path.Combine(AppContext.BaseDirectory, "pgsql", "bin", "pg_dump.exe");
        if (File.Exists(portableWin)) return portableWin;
        return OperatingSystem.IsWindows() ? "pg_dump.exe" : "pg_dump";
    }
}
