using System;
using System.IO;
using System.Text.Json;

namespace SupermercadoERP.Desktop.Services;

public record TerminalConfig(
    long SucursalId,
    short NumeroCaja,
    string Nombre,
    string ApiUrl = "http://localhost:5254"
);

public static class TerminalConfigService
{
    public static string RutaArchivo => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SupermercadoERP",
        "terminal.json");

    public static TerminalConfig CargarOCrear()
    {
        var defecto = new TerminalConfig(
            SucursalId: 1,
            NumeroCaja: 1,
            Nombre: "Caja 1",
            ApiUrl: "http://localhost:5254");

        try
        {
            var dir = Path.GetDirectoryName(RutaArchivo)!;
            Directory.CreateDirectory(dir);

            if (!File.Exists(RutaArchivo))
            {
                var json = JsonSerializer.Serialize(defecto, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(RutaArchivo, json);
                return defecto;
            }

            var contenido = File.ReadAllText(RutaArchivo);
            var cfg = JsonSerializer.Deserialize<TerminalConfig>(contenido);
            if (cfg is null || cfg.SucursalId <= 0 || cfg.NumeroCaja <= 0)
                return defecto;

            var normalizado = cfg with
            {
                Nombre = string.IsNullOrWhiteSpace(cfg.Nombre) ? $"Caja {cfg.NumeroCaja}" : cfg.Nombre,
                ApiUrl = string.IsNullOrWhiteSpace(cfg.ApiUrl) ? "http://localhost:5254" : cfg.ApiUrl.TrimEnd('/')
            };

            // Si el archivo viejo no tenía ApiUrl, actualizarlo en disco
            if (!contenido.Contains("ApiUrl", StringComparison.OrdinalIgnoreCase))
            {
                var json = JsonSerializer.Serialize(normalizado, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(RutaArchivo, json);
            }

            return normalizado;
        }
        catch
        {
            return defecto;
        }
    }
}
