using System;
using System.IO;
using System.Text.Json;

namespace SupermercadoERP.Desktop.Services;

public record TerminalConfig(
    long SucursalId,
    short NumeroCaja,
    string Nombre,
    string ApiUrl = "http://localhost:5254",
    string ImpresoraModo = "ARCHIVO",
    string ImpresoraDestino = "",
    int AnchoTicketChars = 42,
    bool AbrirCajonAlCobrar = true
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
            ApiUrl: "http://localhost:5254",
            ImpresoraModo: "ARCHIVO",
            ImpresoraDestino: "",
            AnchoTicketChars: 42,
            AbrirCajonAlCobrar: true);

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
                ApiUrl = NormalizarApiUrl(cfg.ApiUrl),
                ImpresoraModo = string.IsNullOrWhiteSpace(cfg.ImpresoraModo) ? "ARCHIVO" : cfg.ImpresoraModo.Trim().ToUpperInvariant(),
                ImpresoraDestino = cfg.ImpresoraDestino ?? "",
                AnchoTicketChars = cfg.AnchoTicketChars <= 20 ? 42 : cfg.AnchoTicketChars
            };

            if (!contenido.Contains("ImpresoraModo", StringComparison.OrdinalIgnoreCase))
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

    private static string NormalizarApiUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return "http://localhost:5254";
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return "http://localhost:5254";
        return uri.ToString().TrimEnd('/');
    }
}
